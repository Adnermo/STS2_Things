# 深处章节音乐接入

替换旧的两套按楼层轮换的章节配乐。选材为已确认的 Release02，问号房使用随后试听确认接入的 Event Sync01；不改变 Boss 配乐或精英机制。母带来源校验和、运行文件校验和与帧数见 [素材清单](depths-music-assets.json)。

## 播放规则

| 原生通知／情形 | 深处处理 |
| --- | --- |
| Progress 0 | 探索；只有观察到同一局从其他章节进入深处时才播放一次引子，直接读档不补播 |
| Progress 1 | 同位置切入普通战斗，1.2 秒交接 |
| Progress 4／5 | 同位置切入问号版；宝箱复用问号版 |
| Progress 7，普通战后 | 4 秒内交接回同位置探索，不保留旧版低通战斗声 |
| Progress 3 | 2 秒淡出章节音乐，原生营火环境声保留；章节时钟继续推进 |
| Progress 2／9 | 让位原生商店／商店地图音乐 |
| Progress 6，精英 | entry 主体结束后接一阶段，entry 尾响继续释放 |
| Progress 8，精英 | bridge 主体结束后接二阶段；重复通知不重新入场或倒退 |
| 精英 Progress 7 | 继续播放并用 3 秒余弦包络退下，3.6 秒后从章节起点恢复，0.8 秒淡入 |
| Boss／专属事件音乐 | 让位现有专属通路；不把无专属 Boss 错当精英 |
| 关闭模组 BGM／退出深处／停止运行 | 取消序列，停止并释放自制播放器；关闭 BGM 时恢复原生当前房间状态 |

其他章节交接使用 2 秒互补余弦幅度权重。进入营火后的恢复使用 1.5 秒。打开地图、看卡组等 UI 操作本身不额外发送“探索”；商店地图继续走原生专用通知。

这些过渡时间来自深处试听方案，并非宣称原版 FMOD bank 的自动化常量。原版 C# 负责发送全局 Progress，FMOD bank 负责音乐编排。实现观察 `UpdateTrack(string,float)` 的 Progress，并分别补上直接操作 Proxy 的商店、二阶段、专属音乐通知，不截断原生营火／Ambience 流程。

## 音频实现

`DepthsActMusicController` 负责原生通知、资源、优先级和会话清理；`DepthsMusicSequence` 负责可独立测试的包络和 entry／bridge／退场调度。

探索、普通战斗、问号版使用一个 `AudioStreamSynchronized`，子流均为 48 kHz 双声道、12,068,571 帧。三轨通过同一个混音时钟推进，静音不暂停，状态切换不 Seek。完整混音使用互补幅度权重，避免共同成分在交接时被等功率增益抬高。中途改变目标从当前权重继续。

精英与引子使用独立播放器，entry／bridge 的主体结束点分别为 99,310／198,621 帧，余下尾响与下一段重叠。调度属于当前序列，无后台异步定时器；胜利或新房间会取消尚未开始的后续段落。已经恢复的章节不会在下一房间再次重启。一次性素材没有 `Finished -> Play` 重播回调。

静音章节在营火、商店与专属音乐期间持续推进，是本项目策略；精英恢复章节时从零开始。精英二阶段只响应真实通知。**当前深处遭遇尚未新增二阶段触发机制**；探针注入通知验证播放链，不等于正常游戏已经会触发二阶段。

运行资源为 Ogg Vorbis quality 9，编码不改变音量、不裁剪、不拉伸。编码后解码核对原始帧数。全部八份运行资源在首次接管前装载为压缩流，再启动播放器，不常驻完整 PCM 母带；装载失败恢复原生音乐，不先静音后等待缺失资源。每个播放器按既有 `NativeSfxPlayer` 的默认音量约定应用一次设置增益，上限为 unity。

引擎依据：[Godot 4.5 同步音频容器](https://docs.godotengine.org/en/4.5/classes/class_audiostreamsynchronized.html)、[4.5.1 混音实现](https://github.com/godotengine/godot/blob/4.5.1-stable/modules/interactive_music/audio_stream_synchronized.cpp)。

## 重建与验证

音频母带不放进运行包。需要重新编码时，将本地 `integration-inputs.json` 交给：

```powershell
python scripts/prepare-depths-music.py --inputs <integration-inputs.json> --ffmpeg <ffmpeg.exe>
```

仓库已经包含编码资源和 Godot 导入设置；正常构建不需要母带或 Python。

```powershell
./scripts/test-depths-music.ps1 -GameDir '<游戏目录>' -GodotExe '<Godot 4.5.1 Mono executable>' -DotnetExe '<.NET 9 dotnet.exe>'
```

脚本不安装、不发布，输出至 `build/depths-music/<target>/`：

- 序列测试：三轨互补、重复通知、淡变打断、引子打断、精英进出、桥段中胜利、二阶段锁定、退场中换房和停止。
- 引擎混音：36,213,905 帧，超过三个完整循环；可变混音块、全静音后恢复，与独立参考播放逐采样比较。
- PCK 装载：逐个加载八份资源，核对流类型、帧长和循环设置。
- 原生接口探针：真实游戏程序集与 Harmony，FMOD Proxy 使用测试替身；验证章节状态、专属音乐优先级、精英通知、BGM 开关和原有 Boss 生命周期。
- `evidence.json` 记录游戏 DLL、实现 DLL 与 PCK 哈希，并明确实机、安装状态。

2026-11-29：当前安装 DLL 的 SHA256 为 `ddceb87905b6096deb7be975922e24a53992453675df26df545b1c46b1826c5d`。主项目与探针编译零警告／零错误；上述验证通过。三循环逐采样误差为零；八份资源装载探针的 Godot 静态内存总计约 70 MiB（不是完整游戏进程内存）。

## 验证边界

- 尚未在真实游戏中完整走图试听，也未进行多人音频体验测试；原生接口探针不等于实机通关。
- 本机只有当前游戏程序集，未声称完成 v111.1 客户端验证。
- 循环边缘精英胜利仍会沿循环源继续淡出，未新增专门的任意位置释放尾音。这保证播放连续与取消正确，不保证每个落点都像录音室的自然收奏；需要实机试听判断是否另补释放素材。
- 资源为有损运行编码，帧数与同步校验不能替代主观音质试听。
- 本次工作是源码／资源接入与 PR；未安装到玩家目录，未发布工坊或 GitHub Release。
