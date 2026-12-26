# 接手边缘穹顶计划

**工坊封面确认 · V0.0.25 · M5-06 · 2026-12-26**

采用第二稿构成主义封面，正式文件为 `About/Preview.png`。本次仅更新美术和交接，保留版本号。首发 ZIP 已包含 23 个文件，解压校验通过。可选列表图标暂未制作。作者已有展示截图，可在首次创建后添加到物品页面。

本机 Mods 内的 V0.0.25 仍未放入封面，没有工坊编号。发布前使用最新首发目录，按[发布手册](docs/V0.0.24.md)复核。尚未上传 Steam，发布后保留原编号。

**交接点 V0.0.25 · GD-X15 · 2026-12-26**

主线 `main` 基于 `b0e8ae8`。先读[多机型机库与存档说明](docs/V0.0.25.md)及[T95–98](docs/TESTS.md#t95)。本轮未修改玩家安装或存档，未上传 Steam。

- AirCarrier 按机型保存库存和装配截止时间。仅允许一支机群在外，gdAirModel 绑定出击机型，切换界面和装配其他飞机均不改返航归属。空战、召回和母站转移仍沿用已有机制。
- 旧存档缺少 gdHangar 时读原单机型库存和订单。新版存档不可依靠旧版恢复多机型库存。建议实测前备份。
- 飞机图片来自已加载的地球科技 2。未分发工坊图片。穹顶不再提供开发者模拟受击入口，使用真实来弹复测。工坊准备继续按[发布手册](docs/V0.0.24.md)执行。

**交接点 V0.0.24 · GD-X14 · 2026-12-26**

主线 `main` 基于 `87837e2`。见[工坊操作手册](docs/V0.0.24.md)和[T91–94](docs/TESTS.md#t91)。本轮只更新打包工具、版本号和交接，不改玩法或存档。未发布、未替换本机 V0.0.20，尚无正式工坊编号。

- 构建时使用 `tools/Build-TestPackage.ps1`，默认 Test。首次发布显式选择 FirstUpload，后续只用 Update。在换掉本地安装前先完成保号打包。确认正式编号后可把 `About/PublishedFileId.txt` 纳入版本管理。不要提交测试编号、ZIP 或 DLL。
- 新增运行时资源需同步 `tools/WorkshopFiles.txt`。封面和列表图标会自动收录，本轮先不制作。后续候选版继续完成 T87–90 实机验证，准备宣传图、截图与工坊简介。工坊页面介绍由作者自行编辑。
- 离线验证通过。旧安装被只读检查识别，更新后的实际安装仍须另验。脚本不会代替作者执行上传或验证 Steam 账号归属。

**交接点 V0.0.23 · GD-X13 · 2026-12-26**

主线 `main` 基于 `f5c2496`。先读[六项修复与验证边界](docs/V0.0.23.md)和[T87–90](docs/TESTS.md#t87)。完整打包与四组离线测试已通过，未启动游戏、未更换玩家安装或读写玩家存档。

- 优先实测 T87 和 T88。轨道起点恢复后调用本机 IRBM 的私有无参 PrecomputeArcLength，升级 IRBM 后先跑 VerifyHits。若看到 Cannot rebuild orbital missile arc，核对新签名。不要重新初始化整段飞行。
- 大修改锁机群与轰炸机的登记路径不同。AirContacts.ActiveTarget 先处理诱饵与失锁，再看外部目标和飞机注册表。改动这一段时要同时跑 --air、--terra-only 和 --bomber-only。
- 未改存档键、科技、数值或前置。安装保留 Terra 文件夹和 LoadFolders.xml。上轮未完成的实机项继续保留。

**交接点 V0.0.22 · GD-X12 · 2026-12-26**

主线 `main` 基于 `db197b1`。先读 [自检与修复](docs/V0.0.22.md) 和 [T83–86](docs/TESTS.md#t83)。本轮未启动游戏、未覆盖玩家安装或存档。检查时游戏目录和最近有内容的日志均为 V0.0.20。

- FireControl.Refresh 在开火前按目标重新核算已有拦截数量。DomeScheduler 的设施保护和编组自卫共用卫星锁定复核，ReservedTarget 核对玩家在途防空弹及扩展机群。扫描异常也释放本轮临时对象。
- VerifyHits 新增 Scribe 字段读写、瞄准期间追加拦截、目标丢失或转移测试。可用 --terra-only、--bomber-only 和 --air 分进程测试可选扩展。实际游戏的整档读写、渲染和 TPS 仍待实机验证。
- 本次不改变存档键、造价、平衡参数或前置依赖。安装时保留 Terra 目录和 LoadFolders.xml。

---

**历史交接点 V0.0.21 · GD-X11 · 2026-12-26**

主线 `main` 基于 `95c943f`。玩家反馈 V0.0.20 暂未发现明显问题。先看 [补给与条件加载](docs/V0.0.21.md) 和 [T79–82 实机清单](docs/TESTS.md#t79)。本版基线、离线回归与打包检查通过，尚未启动游戏。

- FireControl、GroupDefense 和 Shiyan33 使用现有弹量及截止时间字段。穹顶平衡模式每个实际开火单元独立扣弹，自卫、手动和自动拦截均适用。对地仍从共享额度扣一发。旧档半仓缺少截止时间时，从首次读档起计时。
- 安装与交接请保留 LoadFolders.xml 及 Terra 目录。航母 Def、中文 DefInjected、运载体补丁均移入该目录。未启用《地球科技 2》时不注册航母。测试无扩展请用独立存档。

---

**历史交接点 V0.0.20 · GD-X10 · 2026-12-26**

主线 `main` 基于 `a207511`。玩家反馈 V0.0.19 测试正常，未逐项列出。先看 [弹容规则与存档](docs/V0.0.20.md) 和 [T76–78 总测清单](docs/TESTS.md#t76)。本版基线、离线回归和解压包校验通过，待实机总测。

- Shiyan33.cs 管理两型试验-33号的弹量和独立反卫星计时。只复用 FireControl 的 PackSize 和 Reload 两个常量，穹顶设置不改变单星弹容。
- OrbitalSatellite.cs 新增 gdShiyanSpent，旧档初次读入按 6 发处理。重点检查中途存读、转移和装填到点时的余弹显示。

---

**历史交接点 V0.0.19 · GD-X09 · 2026-12-26**

主线 `main` 基于 Antigravity 的 `a01b2c0`。保留 V0.0.18 的文案和两条独立发射通知。玩家反馈 V0.0.17 测试正常，未逐项列出。先读 [本版机制与存档](docs/V0.0.19.md) 和 [T70–75 实机清单](docs/TESTS.md#t70)。本版离线通过，未启动游戏。

- 两型试验-33号共用 Shiyan33 和 OrbitalSatellite 的计时逻辑。拦导与反机共用 2500 Tick，反卫星独立。
- OrbitalMagazine 校验研究、飞行阶段和配对。OrbitalCatalog 与 OrbitalConsole 管分类搜索。OrbitalLauncher 的防空分支按对象锁定，AirContacts 按可选程序集绑定机群。新增可空引用 gdOrbitalAirTarget。
- DomeScheduler 判定来弹实际锁定的编组，FireControl 先自卫再处理核威胁。自动自卫消耗共享额度，手动发射库内导弹消耗实物。
- 建议 Antigravity 实机检查装配界面、通知、移动目标和读档，dsh 复核多群齐射与改锁。只装 Harmony 和 IRBM 也要测一轮。

---

**历史交接点 V0.0.18 · 文案改版与重复键修复（承接 GD-X07 / V0.0.17）· 2026-12-26**

主线 `main`。先读 [V0.0.18 变更与交接明细](docs/V0.0.18.md) 与 [V0.0.17 价格表与操作](docs/V0.0.17.md)。玩家反馈 V0.0.16 测试正常，未逐项列出。V0.0.17（T65–T69）与 V0.0.18 文案/发射通知实机显示均尚待游戏内验证。

### V0.0.18 本次修改记录（Antigravity · 2026-12-26）
- **重复语言键修复**：拆分中英文 `Keyed/GoldenDome.xml` 中重复定义的 `GD_Launched`——原键保留给动能拦截弹发射（`Shiyan33.cs`、`DomeWeapons.cs`），新增 `GD_OrbitalMissileLaunched` 供 `Source/GoldenDome/OrbitalLauncher.cs` 发射轨道库导弹使用；另修正中文 `GD_Confirm` 多余空格，并将 `GD_PickMissile`/`GD_PickSatellite` 同步为「任意派系」。
- **介绍文案军事写实风改版**：基于现实参考（试验-33号轨道试验、天基红外预警、高轨同步定点转移、多层反导与 KKV）及 V0.0.16/V0.0.17 实装机制，同步重写中英文介绍：`About/About.xml`（升至 `0.0.18`）、`1.7/Defs/RimDomeResearch.xml`、`1.7/Defs/GoldenDome.xml`、`1.7/Defs/KineticInterceptor.xml` 及对应中文 `DefInjected` 文件。
- **明确保留项**：按用户要求，未改动任何按钮中文标签与按钮描述（`GD_ModeButton`、`GD_WeaponButton`、`GD_ModeDesc`、`GD_BuildWingDesc` 等保持原样），未改动 `packageId`、`defName`、中文 `.label` 或任何存档键。
- **本次验证**：`dotnet build Source/GoldenDome -c Release --no-incremental`（0 警告 0 错误）、`dotnet build tools/VerifyHits -c Release`（0 警告 0 错误）、`VerifyHits.dll` 与 `VerifyHits.dll --air` 全部通过；XML 校验通过，中英文 `Keyed` 为 217 对唯一键、0 重复、占位符一致。未运行 `Check-Baseline.ps1` / `Build-TestPackage.ps1`（本机未装 `pwsh`，已用等价 Windows PowerShell + `dotnet` 跑完全部编译、测试与校验）。
- **未测项与风险**：尚未进 RimWorld 实机检查新介绍文本排版、轨道导弹与动能拦截弹两条通知区分，以及 V0.0.17 的 T65–T69；部署实机测试包时须使用新编译的 `GoldenDome.dll` 配套本版语言文件。
- **下一步与建议接手人**：实机执行 V0.0.17 T65–T69 并顺带抽查 V0.0.18 介绍排版与通知文案；若继续功能开发，可直接基于 `main` 最新提交推进。

---

### V0.0.17 架构与代码速览（延续有效）

1.7/Defs/GoldenDome.xml 维护五种载荷造价。RepairableSatellite.cs 是 CombatGroup 与 AirCarrier 的共用基类，负责状态面板、按载荷计价和确认。确认复用 OrbitalSupply.Pay。CombatGroup.RestoreIntegrity 调用 magazine.Resize 恢复管位，AirCarrier 仅改 hull。没有新增存档键。RepairChecks.cs 从 XML 读取配方，覆盖维修用量和修复后的状态。

WarningNetwork.cs 按 PostAdd 与读档索引导弹，星球视图补绘轨迹。Shiyan33.cs、DomeWeapons.cs、KineticInterceptor.cs 共用目标类型和手动命中规则。AirContacts.cs 处理轰炸机击落。DamagePatches.cs 分派航母与穹顶伤害。OrbitalConsole.cs 与 HangarWindow.cs 共享材料清单。OrbitalMagazine.cs 按成员数限制管位，OrbitalLauncher.cs 再核对弹药是否在管内。

NuclearPayload.cs 维护 15 个核弹头 ID。DomeScheduler.cs 先统计全部锁定，再由 FireControl.cs 腾出未发射通道。AirContacts.cs 对接减员。AirCarrier.cs 保存机库、机群或战斗引用，CarrierBridge.cs 处理可选接口、空战重建和返航。OrbitalMagazine.cs 内的 OrbitalSupply 共用信标扣料。

本机基线、Build-TestPackage.ps1、VerifyHits 的 --air、217 对语言键和解压后 18 项哈希均通过。包与 InstallTest-0.0.17 在 artifacts。未修改游戏和工坊。

既有功能参阅 [V0.0.11 操作和存档](docs/V0.0.11.md) 和 [V0.0.10 导弹库](docs/V0.0.10.md)。OrbitalConsole.cs 负责窗口，OrbitalMagazine.cs 负责材料、订单和库存，OrbitalLauncher.cs 对接 IRBM 瞄准、生成在途弹并保存起点。DomeScheduler.cs 调度装配。GroundStrike.cs 负责选择地图、落点预览、二次确认与两种对地效果。拦截规则见 [V0.0.7](docs/V0.0.7.md)，手动间隔现为 30 Tick。DomeMod.cs 负责全局设置，FireControl.cs 统一扣弹、补充和发射间隔。GroupDefense.cs 保存编组和各单元状态，DomeWeapons.cs 负责手动瞄准、武器切换和激光显示。DomeScheduler.cs 对导弹及可选敌机自动开火。KineticInterceptor.cs 兼容导弹、卫星与敌机，OrbitMath.cs 共享射程圈，试验-33号原参数不变。

## GD-X04 · 已实现

OrbitalCatalog.cs 为《地球科技 2》的 10 款具体运载体追加卫星。OrbitalConsole.cs 做名称、来源、类型与整批物资筛选，OrbitalMagazine.cs 禁止新装配两套专用近防弹药及冥王。AirContacts.cs 按需绑定扩展接口，WarningNetwork.cs 按需展示空中目标。DomeScheduler.cs 复用既有扫描，FireControl.cs 决定护航锁定，GroupDefense.cs 保存 gdEscort，默认关闭。未新增硬依赖或图标。原始依据见[调研记录](docs/IRBM_COMPATIBILITY.md)。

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
- 轨道打击 → 轨道拦截技术准备（普通试验-33号、预警）→ 高轨同步轨道卫星系统（高轨试验-33号）→ 边缘穹顶计划（高轨六星群）。四种载荷适配四款本体载具、《末日天穹》四种及《地球科技 2》十种载具，不硬依赖该扩展。
- V0.0.5 至 V0.0.8 玩家反馈测试正常，未列出分项结果。V0.0.9 未收到分项实测反馈。V0.0.10 玩家反馈正常，尚缺分项记录。历次结果见[测试记录](docs/TESTS.md)。

## 可以直接转交的任务

### 给 Antigravity 或本地工程执行者 · 实机验收 V0.0.17

> 优先跑 T65–69。备份旧档，记录五种载荷单价与载体附加费用。核对核心和靶向器能否运到井内、信标物资增减、修复后的通道与在建订单，以及机群在外时修复和返航。

### 给 DSH 或逻辑开发者 · 维修与回归

> 调价时同步维护 RepairChecks 的预期清单。修理扣料前后检查同一个耐久快照，避免状态变化时重复付款。回归测试中确认修理只恢复管位，旧备弹及付费订单仍由 OrbitalMagazine 管理。

> 若缺线，记录导弹本体和弹头定义、所属派系、进度、预警在线状态及开关前后的差异。检查目标地块是否有效，对照 IRBM 自带轨迹。

> tools/VerifyHits/CarrierChecks.cs 以模拟世界注册服务测试本机 LDR_Air 机型和归属。重点核对实机 Begin、TryJoin、RestoreGroup 与 CompleteReturn 的执行顺序。空战重建后须保持母站归属，不能重复回收。

> 子模组更新后重跑 CompatibilityChecks 的 --air 验证。确认新旧注册表的当前目标优先级，不对空战事件或诱饵开火。冥王与特殊交叉火力不加入新订单，保留旧档库存。飞行中动能弹改锁仍未实现。

## 每次暂停时更新本页

记录日期、任务号、工作分支、已改文件、验证命令与结果、未测项、已知风险、下一步和建议接手人。更新任务勾选与测试证据后按 [GitHub 同步流程](AGENTS.md#github-同步) 提交并核实远端。交接消息附分支和提交链接。无法推送就注明未同步及原因，不将本地成果标成远端已完成。
