# 接手边缘穹顶计划

**交接点 V0.0.6 · M4 穹顶自动拦截初版 · 2026-12-24**

主线 `main`。先看 [V0.0.6 设置、参数和存档](docs/V0.0.6.md)。CombatGroup 和 GroupDefense 管理菜单与存档，FireControl 管理锁定和计时，InterceptorIndex 与 DomeScheduler 统一扫描并对接发射井计数。未增加贴图，试验-33号的手动拦截流程保留。

## 前十分钟

1. 在 [GitHub 仓库](https://github.com/53588424d-pixel/rimwolrdmod-6.3aster-text) 对照分支。按 [AGENTS.md](AGENTS.md) 检查工作区和远端，勿混入上层工作区的其他项目。
2. 先看 [任务书](V0.1_TASK.md) 的首个未完成项，再读 [备忘录开头的勘误](docs/IRBM_API_MEMO.md) 与 [设计依据](docs/DESIGN.md)。接口事实和玩法建议分开处理。
3. Windows 下用 PowerShell 7 从仓库根运行下列只读检查。非默认 Steam 库可传 `-SteamApps`，游戏和工坊分盘可分别传 `-Game` 和 `-Workshop`。

~~~powershell
pwsh -NoProfile -File ./tools/Check-Baseline.ps1
$LASTEXITCODE
dotnet --list-sdks
~~~

返回 0 表示基线匹配且发现 SDK 10，2 表示基线匹配但未列出 SDK 10，1 表示文件、版本或脚本异常。指纹变化需重核相关签名。脚本不启动游戏、不安装依赖。

## 当前证据和未决事项

- 用户已安装 SDK 10.0.405，仍保留 9.0.321。环境脚本返回 0。运行 `dotnet build tools/CompatibilityProbe -c Release --no-incremental` 成功，0 警告、0 错误。两个卫星派生类和一个雷达派生类可编译，输出目录的 DLL 仅 CompatibilityProbe.dll。非默认库可传 `-p:SteamApps=...` 或分设 `-p:GameDir=... -p:WorkshopDir=...`。
- V0.0.1 玩家反馈按键、扣血、退役正常，使用标准6搭载动能反导弹头能扣除成员。近防与受损读档仍待确认。V0.0.2 玩家反馈测试通过。V0.0.3 玩家反馈测试正常，未逐项说明。
- 轨道打击 → 轨道拦截技术准备（两种单星）→ 边缘穹顶计划（六星群）。三种载荷适配四款本体载具及《末日天穹》四种载具，不硬依赖该扩展。
- V0.0.5 玩家反馈测试正常，未列出分项结果。V0.0.6 已运行 `pwsh -NoProfile -File tools/Build-TestPackage.ps1`，离线检查和 17 项解压哈希通过。见 tools/VerifyHits/DefenseChecks.cs 和 [测试记录](docs/TESTS.md)。ZIP 与 InstallTest-0.0.6 在 artifacts，未改动游戏和工坊目录。

## 可以直接转交的任务

### 给 Antigravity 或本地工程执行者 · 实机验收 V0.0.6

> 先跑 T24 和 T07–10，再跑 T12。备份存档，检查旧群默认为待命。拿一个攻击盟友的敌方目标对照三种设置，确认己方弹始终安全。检查锁定时失去预警、损失成员、读档和地面井占用，记录异常及 TPS。

### 给 DSH 或逻辑开发者 · 后续平衡

> 先看试用反馈，再调 FireControl 的 10 Tick 扫描、30 Tick 锁定、85% 单发与 2,500 Tick 独立冷却。饱和上限计入地面任务，不能把两份同目标任务结算为两次销毁。主动打击仍未开发，旧设计中的整群共享冷却已被独立通道取代。

## 每次暂停时更新本页

记录日期、任务号、工作分支、已改文件、验证命令与结果、未测项、已知风险、下一步和建议接手人。更新任务勾选与测试证据后按 [GitHub 同步流程](AGENTS.md#github-同步) 提交并核实远端。交接消息附分支和提交链接。无法推送就注明未同步及原因，不将本地成果标成远端已完成。
