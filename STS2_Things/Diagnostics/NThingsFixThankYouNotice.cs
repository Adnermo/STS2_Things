using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.TestSupport;

namespace STS2_Things.Diagnostics;

internal sealed record BugFixPopupContent(string Title, string Body, string Confirm);

/// <summary>
/// Main-menu waiter that quietly checks tracked newly-submitted F2 bug reports once per session
/// and displays a single merged native NGenericPopup thank-you notice when fixes or replies exist.
/// Players who have never submitted a new F2 report make zero HTTP requests.
/// </summary>
public partial class NThingsFixThankYouNotice : Node
{
    private const string SettingsTable = "settings_ui";
    internal const int MaxDisplayItems = 3;

    internal static bool ShownThisProcess { get; private set; }
    private static bool _checkedEmptyThisProcess;
    private static Task<IReadOnlyList<BugFixNotificationItem>>? _inFlightCheck;
    private static List<BugFixNotificationItem>? _pendingNotifications;

    private double _delay = 2.0; // Wait at least ~2.0s after menu ready + async HTTP completion.
    private string? _dataDir;

    internal static bool IsSuppressed() => NThingsStartupNotice.IsSuppressed();

    internal static bool ShouldAttach()
    {
        if (ShownThisProcess || _checkedEmptyThisProcess || IsSuppressed())
            return false;

        if (_pendingNotifications is { Count: > 0 } || _inFlightCheck is not null)
            return true;

        return BugReportFeedbackInbox.HasPendingTrackedReports(BugRunRecorder.DataDir);
    }

    internal static void ResetProcessStateForTest()
    {
        ShownThisProcess = false;
        _checkedEmptyThisProcess = false;
        _inFlightCheck = null;
        _pendingNotifications = null;
    }

    public override void _Ready()
    {
        if (ShownThisProcess || _checkedEmptyThisProcess || IsSuppressed() || TestMode.IsOn)
        {
            QueueFree();
            return;
        }

        _dataDir = BugRunRecorder.DataDir;
        if (_pendingNotifications is null && _inFlightCheck is null)
        {
            string dataDir = _dataDir;
            Uri endpoint = BugRunRecorder.StatusEndpoint();
            _inFlightCheck = Task.Run(() => BugReportFeedbackInbox.CheckForNotificationsAsync(
                dataDir,
                BugRunRecorder.StatusHttpClient,
                endpoint,
                STS2_ThingsInit.ModVersion));
        }
    }

    public override void _Process(double delta)
    {
        if (ShownThisProcess || _checkedEmptyThisProcess || IsSuppressed() || TestMode.IsOn)
        {
            QueueFree();
            return;
        }

        if (GetParentOrNull<NMainMenu>() is not { } menu)
        {
            QueueFree();
            return;
        }

        bool menuClear = !NThingsStartupNotice.ShouldShow()
            && menu.IsVisibleInTree()
            && !menu.SubmenuStack.SubmenusOpen
            && NModalContainer.Instance is { OpenModal: null };

        if (!menuClear)
        {
            _delay = Math.Max(_delay, 0.35);
        }
        else if (_delay > 0)
        {
            _delay = Math.Max(0.0, _delay - delta);
        }

        if (_pendingNotifications is null)
        {
            if (_inFlightCheck is null)
            {
                QueueFree();
                return;
            }
            if (!_inFlightCheck.IsCompleted)
                return;

            IReadOnlyList<BugFixNotificationItem> fetched;
            try
            {
                fetched = _inFlightCheck.GetAwaiter().GetResult();
            }
            catch (Exception)
            {
                fetched = Array.Empty<BugFixNotificationItem>();
            }
            finally
            {
                _inFlightCheck = null;
            }

            if (fetched.Count == 0)
            {
                _checkedEmptyThisProcess = true;
                QueueFree();
                return;
            }

            _pendingNotifications = fetched.ToList();
        }

        if (!menuClear || _delay > 0 || NModalContainer.Instance is not { OpenModal: null } modal)
            return;

        List<BugFixNotificationItem> items = _pendingNotifications;
        string dataDir = _dataDir ?? BugRunRecorder.DataDir;
        BugFixPopupContent content = BuildPopupContent(items);
        ShowPopup(modal, content, items, dataDir);
        QueueFree();
    }

    private static void ShowPopup(
        NModalContainer modal,
        BugFixPopupContent content,
        List<BugFixNotificationItem> items,
        string dataDir)
    {
        NGenericPopup? popup = null;
        try
        {
            popup = NGenericPopup.Create();
            if (popup is null) return;
            popup.Name = "ThingsFixThankYouNotice";
            modal.Add(popup);

            ShownThisProcess = true;
            _pendingNotifications = null;
            BugReportFeedbackInbox.AcknowledgeNotifications(dataDir, items);

            _ = ObserveConfirmationAsync(popup, content, items, dataDir);
            Log.Info($"[Things] Bug fix thank-you notice shown ({items.Count} item(s)).");
        }
        catch (Exception exception)
        {
            if (ReferenceEquals(modal.OpenModal, popup) && popup is not null) modal.Clear();
            else if (popup is not null && GodotObject.IsInstanceValid(popup)) popup.QueueFree();
            Log.Info("[Things] Skipped bug fix thank-you notice: " + exception.Message);
        }
    }

    private static async Task ObserveConfirmationAsync(
        NGenericPopup popup,
        BugFixPopupContent content,
        List<BugFixNotificationItem> items,
        string dataDir)
    {
        try
        {
            bool hasLoc = HasBugFixNoticeLocKeys();
            LocString bodyLoc;
            LocString headerLoc;
            LocString confirmLoc;
            if (hasLoc)
            {
                bodyLoc = new LocString(SettingsTable, "THINGS_BUG_FIX_NOTICE.body");
                bodyLoc.Add("Body", content.Body);
                headerLoc = new LocString(SettingsTable, "THINGS_BUG_FIX_NOTICE.title");
                confirmLoc = new LocString(SettingsTable, "THINGS_BUG_FIX_NOTICE.confirm");
            }
            else
            {
                bodyLoc = new LocString(SettingsTable, "THINGS_STARTUP_NOTICE.body");
                headerLoc = new LocString(SettingsTable, "THINGS_STARTUP_NOTICE.title");
                confirmLoc = new LocString(SettingsTable, "THINGS_STARTUP_NOTICE.confirm");
            }

            Task<bool> waitTask = popup.WaitForConfirmation(bodyLoc, headerLoc, null, confirmLoc);
            if (!hasLoc && popup.GetNodeOrNull<NVerticalPopup>("VerticalPopup") is { } verticalPopup)
            {
                verticalPopup.SetText(content.Title, content.Body);
            }
            await waitTask;
            BugReportFeedbackInbox.AcknowledgeNotifications(dataDir, items);
        }
        catch (Exception)
        {
            // Popup dismissal or scene teardown must never surface unhandled task exceptions.
        }
    }

    internal static bool HasBugFixNoticeLocKeys()
    {
        try
        {
            return LocManager.Instance is not null
                && LocString.Exists(SettingsTable, "THINGS_BUG_FIX_NOTICE.title")
                && LocString.Exists(SettingsTable, "THINGS_BUG_FIX_NOTICE.body")
                && LocString.Exists(SettingsTable, "THINGS_BUG_FIX_NOTICE.confirm");
        }
        catch (Exception)
        {
            return false;
        }
    }

    internal static LocString CreateBodyLocString(IReadOnlyList<BugFixNotificationItem> items)
    {
        BugFixPopupContent content = BuildPopupContent(items);
        var bodyLoc = new LocString(SettingsTable, "THINGS_BUG_FIX_NOTICE.body");
        bodyLoc.Add("Body", content.Body);
        return bodyLoc;
    }

    internal static BugFixPopupContent BuildPopupContent(
        IReadOnlyList<BugFixNotificationItem> items,
        string? languageOverride = null)
    {
        string title = FormatLoc(
            "THINGS_BUG_FIX_NOTICE.title",
            "Bug 修复致谢",
            "Bug Fix Thank-You",
            languageOverride);
        string confirm = FormatLoc(
            "THINGS_BUG_FIX_NOTICE.confirm",
            "我知道了",
            "Got it",
            languageOverride);

        if (items is null || items.Count == 0)
            return new BugFixPopupContent(title, string.Empty, confirm);

        var sb = new StringBuilder(256);
        bool multiple = items.Count > 1;
        if (multiple)
        {
            sb.Append(FormatLoc(
                "THINGS_BUG_FIX_NOTICE.intro",
                "感谢你之前的 F2 反馈！以下问题已有进展：",
                "Thanks for your F2 feedback! Updates on your reports:",
                languageOverride));
            sb.Append("\n\n");
        }

        int displayCount = Math.Min(items.Count, MaxDisplayItems);
        for (int i = 0; i < displayCount; i++)
        {
            if (i > 0)
                sb.Append('\n');

            BugFixNotificationItem item = items[i];
            if (!multiple)
            {
                string headline = FormatItemHeadline(item, languageOverride);
                sb.Append(headline);

                if (!string.IsNullOrWhiteSpace(item.Excerpt))
                {
                    string escapedExcerpt = BugReportFeedbackInbox.EscapeBbCode(item.Excerpt);
                    string excerptLine = FormatLoc(
                        "THINGS_BUG_FIX_NOTICE.excerpt",
                        "[color=#B8C0CC]原反馈：「{Excerpt}」[/color]",
                        "[color=#B8C0CC]Your report: \"{Excerpt}\"[/color]",
                        languageOverride,
                        ("Excerpt", escapedExcerpt));
                    sb.Append('\n').Append(excerptLine);
                }

                if (!string.IsNullOrWhiteSpace(item.PlayerReply))
                {
                    string escapedReply = BugReportFeedbackInbox.EscapeBbCode(item.PlayerReply);
                    string replyLine = FormatLoc(
                        "THINGS_BUG_FIX_NOTICE.author_reply",
                        "[gold]作者回复：[/gold]{Reply}",
                        "[gold]Author reply:[/gold] {Reply}",
                        languageOverride,
                        ("Reply", escapedReply));
                    sb.Append("\n\n").Append(replyLine);
                }
            }
            else
            {
                string badge = FormatMultiItemBadge(item, languageOverride);
                sb.Append("• ").Append(badge);
                if (!string.IsNullOrWhiteSpace(item.Excerpt))
                {
                    string escapedExcerpt = BugReportFeedbackInbox.EscapeBbCode(item.Excerpt);
                    bool isZhs = IsChineseLanguage(languageOverride);
                    sb.Append(isZhs ? $"：[color=#B8C0CC]「{escapedExcerpt}」[/color]" : $": [color=#B8C0CC]\"{escapedExcerpt}\"[/color]");
                }

                if (!string.IsNullOrWhiteSpace(item.PlayerReply))
                {
                    string escapedReply = BugReportFeedbackInbox.EscapeBbCode(item.PlayerReply);
                    string replyLine = FormatLoc(
                        "THINGS_BUG_FIX_NOTICE.author_reply",
                        "[gold]作者回复：[/gold]{Reply}",
                        "[gold]Author reply:[/gold] {Reply}",
                        languageOverride,
                        ("Reply", escapedReply));
                    sb.Append("\n  ").Append(replyLine);
                }
            }
        }

        if (items.Count > MaxDisplayItems)
        {
            int overflow = items.Count - MaxDisplayItems;
            string moreLine = FormatLoc(
                "THINGS_BUG_FIX_NOTICE.more_count",
                "……以及另外 [gold]{Count}[/gold] 条已有进展的反馈，再次感谢您的支持！",
                "...and [gold]{Count}[/gold] more updated report(s). Thank you again for your support!",
                languageOverride,
                ("Count", overflow));
            sb.Append("\n\n").Append(moreLine);
        }

        return new BugFixPopupContent(title, sb.ToString(), confirm);
    }

    private static bool IsChineseLanguage(string? languageOverride)
    {
        string? activeLang = languageOverride;
        if (activeLang is null)
        {
            try
            {
                activeLang = LocManager.Instance?.Language;
            }
            catch (Exception)
            {
                activeLang = null;
            }
        }
        return string.Equals(activeLang, "zhs", StringComparison.OrdinalIgnoreCase);
    }

    private static string FormatMultiItemBadge(BugFixNotificationItem item, string? languageOverride)
    {
        if (string.Equals(item.State, "fixed", StringComparison.OrdinalIgnoreCase))
        {
            if (item.IsFixedInCurrentVersion || string.IsNullOrWhiteSpace(item.FixedInVersion))
            {
                if (!string.IsNullOrWhiteSpace(item.FixedInVersion))
                {
                    return FormatLoc(
                        "THINGS_BUG_FIX_NOTICE.multi_fixed_current",
                        "[gold]v{Version} 已修复[/gold]",
                        "[gold]Fixed in v{Version}[/gold]",
                        languageOverride,
                        ("Version", BugReportFeedbackInbox.EscapeBbCode(item.FixedInVersion)));
                }

                return FormatLoc(
                    "THINGS_BUG_FIX_NOTICE.multi_fixed_current_no_version",
                    "[gold]此版本已修复[/gold]",
                    "[gold]Fixed in this version[/gold]",
                    languageOverride);
            }

            return FormatLoc(
                "THINGS_BUG_FIX_NOTICE.multi_fixed_newer",
                "[gold]v{Version} 已修复[/gold]（更新生效）",
                "[gold]Fixed in v{Version}[/gold] (update mod)",
                languageOverride,
                ("Version", BugReportFeedbackInbox.EscapeBbCode(item.FixedInVersion)));
        }

        return FormatLoc(
            "THINGS_BUG_FIX_NOTICE.multi_replied",
            "[gold]作者回复[/gold]",
            "[gold]Author reply[/gold]",
            languageOverride);
    }

    private static string FormatItemHeadline(BugFixNotificationItem item, string? languageOverride)
    {
        if (string.Equals(item.State, "fixed", StringComparison.OrdinalIgnoreCase))
        {
            if (item.IsFixedInCurrentVersion || string.IsNullOrWhiteSpace(item.FixedInVersion))
            {
                if (!string.IsNullOrWhiteSpace(item.FixedInVersion))
                {
                    return FormatLoc(
                        "THINGS_BUG_FIX_NOTICE.fixed_current",
                        "您提交的 Bug 已在此版本（[gold]v{Version}[/gold]）修复，感谢您的支持！",
                        "Your reported bug has been fixed in this version ([gold]v{Version}[/gold]). Thank you for your support!",
                        languageOverride,
                        ("Version", BugReportFeedbackInbox.EscapeBbCode(item.FixedInVersion)));
                }

                return FormatLoc(
                    "THINGS_BUG_FIX_NOTICE.fixed_current_no_version",
                    "您提交的 Bug 已在此版本修复，感谢您的支持！",
                    "Your reported bug has been fixed in this version. Thank you for your support!",
                    languageOverride);
            }

            return FormatLoc(
                "THINGS_BUG_FIX_NOTICE.fixed_newer",
                "您提交的 Bug 已在 [gold]v{Version}[/gold] 修复，更新模组后即可生效，感谢您的支持！",
                "Your reported bug has been fixed in [gold]v{Version}[/gold]. Update the mod to get the fix — thank you for your support!",
                languageOverride,
                ("Version", BugReportFeedbackInbox.EscapeBbCode(item.FixedInVersion)));
        }

        return FormatLoc(
            "THINGS_BUG_FIX_NOTICE.replied",
            "关于你之前提交的反馈，作者回复了你：",
            "The author replied to your previous feedback:",
            languageOverride);
    }

    private static string FormatLoc(
        string key,
        string fallbackZhs,
        string fallbackEng,
        string? languageOverride,
        params (string Name, object Value)[] args)
    {
        try
        {
            bool useLiveLoc = LocManager.Instance is not null
                && (languageOverride is null
                    || string.Equals(LocManager.Instance.Language, languageOverride, StringComparison.OrdinalIgnoreCase))
                && LocString.Exists(SettingsTable, key);

            if (useLiveLoc)
            {
                var loc = new LocString(SettingsTable, key);
                for (int i = 0; i < args.Length; i++)
                {
                    (string name, object value) = args[i];
                    if (value is string s)
                        loc.Add(name, s);
                    else if (value is int n)
                        loc.Add(name, (decimal)n);
                    else
                        loc.AddObj(name, value);
                }

                string formatted = loc.GetFormattedText();
                if (!string.IsNullOrWhiteSpace(formatted))
                    return formatted;
            }
        }
        catch (Exception)
        {
            // Fall back to embedded copy if localization table is unavailable or unloaded.
        }

        string? activeLang = languageOverride;
        if (activeLang is null)
        {
            try
            {
                activeLang = LocManager.Instance?.Language;
            }
            catch (Exception)
            {
                activeLang = null;
            }
        }

        string template = string.Equals(activeLang, "zhs", StringComparison.OrdinalIgnoreCase)
            ? fallbackZhs
            : fallbackEng;

        for (int i = 0; i < args.Length; i++)
        {
            template = template.Replace("{" + args[i].Name + "}", args[i].Value?.ToString() ?? string.Empty, StringComparison.Ordinal);
        }

        return template;
    }
}

[HarmonyPatch(typeof(NMainMenu), nameof(NMainMenu._Ready))]
internal static class ThingsFixThankYouNoticePatch
{
    private static void Postfix(NMainMenu __instance)
    {
        if (NThingsFixThankYouNotice.ShouldAttach())
        {
            __instance.AddChildSafely(new NThingsFixThankYouNotice { Name = "ThingsFixThankYouNoticeWaiter" });
        }
    }
}
