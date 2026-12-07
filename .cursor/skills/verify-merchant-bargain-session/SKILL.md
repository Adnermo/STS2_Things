---
name: verify-merchant-bargain-session
description: >
  Checks the merchant-bargain shop session: a fight starts only on the stocked
  eligible click that reaches the trigger count, clicks during the fight change
  nothing, the negotiated price stays on the winning stocked entry, and a loss
  or a successful purchase consumes the shop. Use when editing
  MerchantBargainSession, TriggerAttempt, or the bargain call sequence in
  MerchantBargainManager (TryIntercept, ResolveFightAndPurchaseAsync,
  PurchaseAtNegotiatedPriceAsync), including a second bargain, a discount on
  the wrong item, or a click counted during the fight.
---

# 核对商人议价会话

## 性质

同一次商店会话里，只有「有库存且差价合格、并把该商品的次数计到触发次数」的那一次点击会开战；`FightInProgress` 为真时任何点击都返回 `Suppress` 且不改次数和报价，为假时不会返回 `Suppress`；议价购买只对仍有库存的胜者给出，价格就是 `MarkFightWon` 写入的非负整数；输掉或购买成功会消费会话并清掉报价，之后的点击不再开战也不再给出议价价；出错重置会清掉报价，并把正在打的那一件放回差一次就开战。

危害：玩家在同一家商店打出第二次议价，战斗过程中的点击改动次数，或用议价价买到另一件商品。

## 覆盖

| 执行 | 文件 | 方法 |
| --- | --- | --- |
| 是，直接调用 | `STS2_Things/Features/MerchantBargain/MerchantBargainSession.cs` | `RegisterAttempt`（27–61，开战压制在 32–35，胜者报价在 37–42，消费与库存在 44–47，计数在 49–60）、`MarkFightWon`（68–73）、`MarkFightLost`（75–79）、`MarkPurchaseSucceeded`（81–85）、`ResetFightAfterError`（87–91）、`EndFight`（93–96） |
| 只读常量 | `STS2_Things/Features/MerchantBargain/MerchantBargainRules.cs` | `TriggerAttempt`（15）。`IsEligibleShortfall` 与 `EvaluateRound` 不在这次检查里 |
| 否，只对照调用顺序 | `STS2_Things/Features/MerchantBargain/MerchantBargainManager.cs` | `TryIntercept`（41–113）、`ResolveFightAndPurchaseAsync`（158–274）、`PurchaseAtNegotiatedPriceAsync`（276–356） |

同步提交：`3e4bae832b81d3993085cfc00c53592b5e850555`。这次确认时，上表三个产品文件与该提交一致。只改检查器或本技能时，不要把同步提交往前拨。产品文件变了，要等下面的「改完以后」做完，再写成你复核通过的那次提交。若填写哈希本身又多出一次只改本技能的提交，产品文件相对该哈希必须没有新的差异。

## 工具

没有能在这份 C# 上跑的验证器，仓库工具链里也没有。事件顺序通常会写成 TLA+，但那是会话方法的另一份抄本，改坏 `MerchantBargainSession.cs` 时它仍然会通过。这次检查编译真实的 `MerchantBargainSession.cs` 和 `MerchantBargainRules.cs`，对真实方法做穷尽执行。方法体没有手写模型。

`RelicPickingFightMove` 的桩只为让 `MerchantBargainRules.cs` 在没有 `sts2.dll` 时能编译。检查不调用 `EvaluateRound`，桩的枚举序不是游戏里的序。

## 运行

在仓库根目录：

```bash
tools/MerchantBargainSessionVerify/verify.sh
```

Windows PowerShell：

```powershell
powershell -ExecutionPolicy Bypass -File scripts/test-merchant-bargain-session.ps1
```

需要 .NET SDK 9.x（兼容通过 `global.json` 向上滚动到更新主版本）。脚本优先查找 `dotnet`，找不到时尝试 `${HOME}/.dotnet/dotnet` 与 `/c/Program Files/dotnet/dotnet`。

退出码：`0` 通过，`1` 性质失败，`2` 检查器自身有错或没走到该走到的局面。通过时会打印状态数和转移数。确认运行是 115 个状态、1040 次转移、`TriggerAttempt` 为 5。状态数不是断言；出口码和覆盖缺口才是。

## 界限

对当前代码这是穷尽，不是抽样。

- 两个不同引用（输出里叫 relic 和 card）。会话只用引用相等，报价槽只有一个，次数按商品分开。第三件商品的角色与「不是胜者的那一件」相同。
- `isStocked` 与 `isEligible` 在每次点击上自由取值。金币、标价和库存会在点击之间变化；差价是否落在 20 金以内由 `IsEligibleShortfall` 决定，不在这里。
- 搜索里的价格是 0 和 81。`MarkFightWon` 只保存这个 `int`，不做运算，所以它们代表每一个非负价格。快照分开记录 `WinningEntry` 和 `WinningPrice`：胜者被清掉时，留下的价格仍算报价还在。负数在搜索之外单独调用一次：必须抛 `ArgumentOutOfRangeException`，且会话保持刚构造的样子。管理器传入的是 `Math.Min(player.Gold, entry.Cost)`（243 行），不会为负。
- `TriggerAttempt` 必须在 1 到 12 之间，否则检查拒绝运行，不去抽样。当前值是 5，12 的上限没有裁掉这个值。
- 一次 `MerchantBargainSession` 对应管理器里一个玩家库存上的一个 `InventoryState`。
- `MarkFightLost` 与 `EndFight`、`MarkPurchaseSucceeded` 与 `EndFight`、`ResetFightAfterError` 与 `EndFight` 各是一步。管理器在这些调用之间没有 `await`（失败返回在 237 行，`finally` 在 262–264 行；成功购买在 295 / 345 行，同样落到这个 `finally`；异常重置在 171–253 行）。战斗已经结束后的重试购买只调用 `MarkPurchaseSucceeded`。
- 战斗标志为真时的 `RegisterAttempt` 包含在搜索里。这是会话自己的第一步，探针也会直接调用它。

## 读失败

`FAIL` 下面是一句违反了哪一条，然后是编号步骤，用的是这些方法的名字。把步骤在 `MerchantBargainSession<object>` 上重放。

- 每一步都能在管理器的上述方法里发生，或是战斗进行中的一次 `RegisterAttempt`：这是会话的缺陷。按步骤说明危害。不要改性质、不要改搜索让它变绿，也不要改产品代码，除非用户要求修。
- 有一步在管理器和 `RegisterAttempt` 里都不会发生：检查器的文法错了。按源码改正文法，再跑。不要把它写成产品缺陷。
- 输出以 `HARNESS ERROR` 或 `HARNESS COVERAGE GAP` 开头：检查没有证明性质。先修检查器。只有源码里对应的路径已经不存在时，才回到「改完以后」判断这是故意改了承诺，还是产品把这条路弄断了。

## 改完以后

先看差异落在上表的哪一格。

- 产品文件相对同步提交没有实质变化：直接跑。通过就保持同步提交不动。
- `MerchantBargainManager` 的调用顺序变了（多了 `await`、胜负和重置不再紧挨着 `EndFight`、购买成功不再调用 `MarkPurchaseSucceeded`）：先按新源码改 `tools/MerchantBargainSessionVerify/Program.cs` 里的 `Actions`，再跑。不要为了通过而改文法。
- 承诺是故意改的：探针、注释或发布说明里要有这句话。改本技能的性质句和 `Program.cs` 里对应的判断。提交说明写下旧句、新句和证据。
- 产品变了，但没有证据说承诺也变了：跑完若失败，按上一节当缺陷报告。

性质或文法改过并重新通过之后，在真实代码上做一次会失败的破坏，确认检查仍然抓得到，然后还原。还原后必须回到通过。破坏用下一节的开战压制；若这次改动移走了那段，就删掉新代码里顶替它的那个判断。两步都做完，才把同步提交改成你复核的那次提交。

## 已做过的破坏

下面四次都改的是 `MerchantBargainSession.cs`，检查都以退出码 1 失败，随后已还原。还原后的通过仍是 115 个状态、1040 次转移。

1. 删掉 `RegisterAttempt` 开头的 `FightInProgress` 判断（32–35 行）。最短反例在第五次合格点击 `StartFight` 之后，下一次 `RegisterAttempt(relic, isStocked: false, isEligible: false)` 返回 `PassThrough`。
2. 胜者分支不再看 `ReferenceEquals`，任何有库存的商品都返回 `PurchaseAtNegotiatedPrice`。反例是 relic 以价格 0 获胜且购买失败后，`RegisterAttempt(card, isStocked: true, isEligible: false)` 返回 `PurchaseAtNegotiatedPrice`。
3. 去掉 `Consumed ||`。`MarkFightLost(); EndFight()` 之后，下一次有库存且合格的点击返回 `StartFight`。
4. `ClearWinningOffer` 只把 `WinningEntry` 置空，留下 `WinningPrice`。`MarkFightWon(relic, 0)` 之后 `MarkPurchaseSucceeded(); EndFight()` 仍带着 `winningPrice=0`。

下一次要证明检查还能失败时，重复第 1 种，然后还原。不要把破坏留在树里。

## 不覆盖

- `IsEligibleShortfall` 的 20 金边界，以及猜拳的 `EvaluateRound`。探针 `tools/MerchantBargainProbe/MerchantBargainProbeNode.cs` 有固定用例，不是这次穷尽。
- `TryIntercept` 在 55–58 行：战斗进行中且未命中价格覆盖或 `BypassInterceptEntries` 时，管理器在调用 `RegisterAttempt` 之前就返回。删掉这一行时，会话自己的压制仍然在。本检查不编译管理器。
- `TryIntercept` 在 65–70 行：价格覆盖或 `BypassInterceptEntries`（38、285、303 行）已经写下时，点击会交回原生购买，不进会话。战斗过程中的第一次购买有 `BlockInput`（165 行，`UnblockInput` 在 `finally` 271 行）。购买失败、战斗结束后的重试没有再挡住输入。这段要游戏程序集才能跑。
- 原生扣金、库存、遗物、多人价格消息 `ThingsMerchantBargainPriceMessage`。
- 两个以上的商品，以及 `TriggerAttempt` 大于 12 的抽样。

产品改动绕过了本技能时，按「改完以后」的步骤对照源码同步更新检查器与本文档；只改检查，不改产品，除非用户要求修缺陷。
