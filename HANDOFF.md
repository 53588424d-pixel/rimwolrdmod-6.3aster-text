# 接手边缘穹顶计划

**交接点 V0.0.11 · M4-15–16 扩展载体、预警与机群护航 · 2026-12-25**

主线 `main`。先读 [V0.0.11 操作和存档](docs/V0.0.11.md) 和 [V0.0.10 导弹库](docs/V0.0.10.md)。OrbitalConsole.cs 负责窗口，OrbitalMagazine.cs 负责材料、订单和库存，OrbitalLauncher.cs 对接 IRBM 瞄准、生成在途弹并保存起点。DomeScheduler.cs 调度装配。GroundStrike.cs 负责选择地图、落点预览、二次确认与两种对地效果。拦截规则见 [V0.0.7](docs/V0.0.7.md)，手动间隔现为 30 Tick。DomeMod.cs 负责全局设置，FireControl.cs 统一扣弹、补充和发射间隔。GroupDefense.cs 保存编组和各单元状态，DomeWeapons.cs 负责手动瞄准、武器切换和激光显示。DomeScheduler.cs 只对导弹自动开火。KineticInterceptor.cs 兼容两种目标，OrbitMath.cs 共享射程圈，试验-33号原参数不变。

## GD-X04 · 已实现

OrbitalCatalog.cs 为《地球科技 2》的 10 款具体运载体追加卫星。OrbitalConsole.cs 做名称、来源、类型与整批物资筛选，OrbitalMagazine.cs 禁止新装配两套专用近防弹药及冥王。AirContacts.cs 只读可选接口，WarningNetwork.cs 按需展示空中目标。DomeScheduler.cs 复用既有扫描，FireControl.cs 决定护航锁定，GroupDefense.cs 保存 gdEscort，默认关闭。未新增硬依赖或图标。原始依据见[调研记录](docs/IRBM_COMPATIBILITY.md)。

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
- 轨道打击 → 轨道拦截技术准备（两种单星）→ 边缘穹顶计划（六星群）。三种载荷适配四款本体载具、《末日天穹》四种及《地球科技 2》十种载具，不硬依赖该扩展。
- V0.0.5 至 V0.0.8 玩家反馈测试正常，未列出分项结果。V0.0.9 未收到分项实测反馈。V0.0.10 玩家反馈正常，尚缺分项记录。V0.0.11 已运行 `pwsh -NoProfile -File tools/Build-TestPackage.ps1`，离线测试、153 对语言键及 17 项解压哈希通过。见 [测试记录](docs/TESTS.md)。ZIP 与 InstallTest-0.0.11 在 artifacts，未改动游戏和工坊目录。

## 可以直接转交的任务

### 给 Antigravity 或本地工程执行者 · 实机验收 V0.0.11

> 先跑 T39–43，特别检查东风-61A 的继承载荷、来源和按整批物资筛选、失锁与诱饵切换。用「保护我方设施」+ 分散 + 机群护航隔离测试，避免其他策略本来就会拦截而误判护航效果。

### 给 DSH 或逻辑开发者 · 后续平衡

> 子模组更新后重跑 CompatibilityChecks 的 --air 验证。确认新旧注册表的当前目标优先级，不对空战事件或诱饵开火。冥王与特殊交叉火力不加入新订单，保留旧档库存。手动攻击飞机和穹顶动能弹改锁未列入本次实现。

## 每次暂停时更新本页

记录日期、任务号、工作分支、已改文件、验证命令与结果、未测项、已知风险、下一步和建议接手人。更新任务勾选与测试证据后按 [GitHub 同步流程](AGENTS.md#github-同步) 提交并核实远端。交接消息附分支和提交链接。无法推送就注明未同步及原因，不将本地成果标成远端已完成。
