# 接手边缘穹顶计划

**交接点 V0.0.4 · M3-1 全域预警 · 2026-12-24**

主线 `main`。按 [V0.0.4 说明](docs/V0.0.4.md) 复现。WarningNetwork.cs 提供预警星索引、IRBM 探测后置补丁与目标菜单。OrbitalSatellite.cs 处理注册、状态和按钮。保留原包 ID、Def 和存档键，新增世界组件无持久字段。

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
- V0.0.4 运行 `pwsh -NoProfile -File tools/Build-TestPackage.ps1` 通过。离线测试见 tools/VerifyHits/WarningChecks.cs 和 [测试记录](docs/TESTS.md)。artifacts 下有 ZIP 和 InstallTest-0.0.4，均不入库。本次没有启动游戏或改动游戏和工坊目录。

## 可以直接转交的任务

### 给 Antigravity 或本地工程执行者 · 实机验收 V0.0.4

> 先跑 T22。禁用开发模式，备份 V0.0.3 有星存档，验证读档即在线、无地面雷达下识别和目标定位、多星接替及最后一星失效。区分过境开关、来袭暂停与地面武器提前锁定。记录镜头是否定位到当前轨道位置。

### 给 DSH 或逻辑开发者 · 后续双星计划

> 全域二级识别已交付。先看 [覆盖公式](docs/COVERAGE.md)，确认是否需要区域模式再改动。目标清单包括己方与过境目标，不能直接用作可攻击清单。试验-33号仍未启用作战，后续只允许导弹和卫星目标，无对地打击，冷却长于穹顶卫星打击群。见 T20。

## 每次暂停时更新本页

记录日期、任务号、工作分支、已改文件、验证命令与结果、未测项、已知风险、下一步和建议接手人。更新任务勾选与测试证据后按 [GitHub 同步流程](AGENTS.md#github-同步) 提交并核实远端。交接消息附分支和提交链接。无法推送就注明未同步及原因，不将本地成果标成远端已完成。
