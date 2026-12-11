using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using STS2_Things.Cards;
using STS2_Things.Relics;

namespace STS2_Things.RestSite;

public sealed class ThingsForgeStarBlankRestSiteOption(Player owner) : RestSiteOption(owner)
{
    private RelicModel? _forgedRelic;

    public override string OptionId => "THINGS_FORGE_STAR";

    public override async Task<bool> OnSelect()
    {
        _forgedRelic = null;

        ThingsStarBlankQuest? quest = Owner.Deck.Cards.OfType<ThingsStarBlankQuest>().FirstOrDefault();
        if (quest == null)
            return false;

        RelicModel[] allCandidates =
        [
            ModelDb.Relic<ThingsStarBlade>(),
            ModelDb.Relic<ThingsStarAegis>(),
            ModelDb.Relic<ThingsStarMirror>(),
        ];

        RelicModel[] unowned = allCandidates
            .Where(r => Owner.GetRelicById(r.Id) == null)
            .ToArray();
        RelicModel[] pool = unowned.Length > 0 ? unowned : allCandidates;

        // Draw from per-player Rewards RNG so concurrent multiplayer RestSite clicks remain order-independent.
        RelicModel chosen = Owner.PlayerRng.Rewards.NextItem(pool)!.ToMutable();

        // Obtain the chosen relic before RemoveFromDeck so a broken third-party card-art mod
        // throwing inside NCard.UpdateVisuals during the removal preview cannot consume the quest without reward.
        await RelicCmd.Obtain(chosen, Owner);

        quest = Owner.Deck.Cards.OfType<ThingsStarBlankQuest>().FirstOrDefault();
        if (quest != null)
        {
            PlayerCmd.CompleteQuest(quest);
            await CardPileCmd.RemoveFromDeck(quest);
        }

        _forgedRelic = chosen;
        return true;
    }

    public override Task DoRemotePostSelectVfx()
    {
        if (_forgedRelic == null)
            return Task.CompletedTask;

        NRestSiteCharacter? character = NRestSiteRoom.Instance?.Characters.FirstOrDefault(c => c.Player == Owner);
        if (character == null)
            return Task.CompletedTask;

        NRelicFlashVfx? vfx = NRelicFlashVfx.Create(_forgedRelic);
        if (vfx == null)
            return Task.CompletedTask;

        character.AddChildSafely(vfx);
        vfx.Position = Vector2.Zero;
        return Task.CompletedTask;
    }
}
