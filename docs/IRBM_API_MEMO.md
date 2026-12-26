# IRBM 1.7 天基反导（金穹计划）接口与数据结构备忘录

> 基线环境：RimWorld `1.7.5041 rev1065`（CoreCLR/Waylith 架构，托管 DLL 直接位于游戏根目录，不再位于 `RimWorldWin64_Data\Managed`）。
> 核对范围：IRBM 1.7 本体（工坊 `3854506822`）、CIWS 解限参考子 Mod（工坊 `3860963583`）、可选 XML 参考（工坊 `3843324941`；`3849014438` 本地未订阅已跳过）及 `Assembly-CSharp.dll` 定向基类抽查。

## V0.0.25 · GD-X15 机库分型与机型预览

本机《地球科技 2》1.7 的 LDR_Air.dll 经定向核对，地面 CompAircraftNest.AllKinds 收集 AircraftKindDef，按各机型 swarmSize 补充库存。MaxSquadrons = 10 限制独立编队数，不是机库允许存放的机型数。Dialog_AircraftNest 经 UiIcons.ForKind(AircraftKindDef) 取 swarmWorldObjectDef.texture 并等比绘制。航母继续按地面目录过滤有效机群，按 defName 区分库存，直接读取已加载模组对应贴图，不分发第三方图片。沿用单支在外机群和原返航关联。

## V0.0.24 · GD-X14 工坊上传边界

本机 RimWorld 1.7.5041 rev1065 定向检查 `Verse.Steam.Workshop`、`Verse.ModMetaData`、`Verse.ModLoadFolders` 和 `RimWorld.Page_ModsConfig`。开发者模式下，Steam 已初始化时可在本地 Mod 的「更多操作」中上传。创建时写入 `About/PublishedFileId.txt`，存在有效编号时按该编号更新。游戏会检查 LoadFolders 引用的目录是否存在，包括条件目录。

- 创建和更新都会提交标题，只有创建时提交简介。页面上另写的介绍在该版本更新时保留。上传内容取自本地 Mod 文件夹或游戏生成的暂存目录。
- 找不到 `About/Preview.png` 时游戏记录警告并跳过封面。预检可提示，不因缺图阻止本轮技术打包。脚本不调用 Steam，不替换安装目录。

## V0.0.23 · GD-X13 在途弹道与防空改锁

- 本机 IRBM 1.7 的 `WorldObjectComp_Missile.PostExposeData` 在 PostLoadInit 调用私有无参 `void PrecomputeArcLength()`。未保存的 `cachedStartVec` 此时可能按地表恢复。还原轨道起点并使 `cachedSphericalDistance` 失效后，重新调用此方法会通过 `TotalSphericalDistance` 刷新高度差、弧长表及分段数据。仅处理本模组记录的非防空弹，保留射程比例、已飞距离和阶段，不重跑 InitializeFlight。
- 本机可选大修的 `DecoyOverhaul.BindPostfix` 在 Bind 返回前检查诱饵，`TryAttractAtBind` 仅对战略轰炸机生效。真诱饵绑定仍算已发射，但不能算作飞机占用。
- 大修的机群改锁写入 `externalTarget`，轰炸机绑定可仅写 YQY 注册表。其飞行更新在外部目标后依次查机群和轰炸机注册表，旧导弹或卫星字段可能仍在。护航、在途占用与旧目标保护应以当前锁定为准，失锁或诱饵优先排除。

## V0.0.22 · GD-X12 火控复核与存档自检

2026-12-26，1.7.5041 rev1065。用工坊 IRBM_AA_LostLock.dll 的 LostLockStates.Get 和实际 WorldObject_Missile 复现 lost 为真时仍保留 targetSatellite 的情形。设施保护、编组自卫和友方在途占用须统一核对当前锁定。分散与饱和的目标占用上限在开火前复核。用 ilspycmd 核对 Verse.ScribeSaver.InitSaving、FinalizeSaving、ScribeLoader.InitLoading 及 Scribe_Values.Look，离线检测只对工作区临时 XML 操作。

## V0.0.21 · GD-X11 空天航母条件加载

2026-12-26，在 1.7.5041 rev1065 用 ilspycmd 核对 Assembly-CSharp.dll。Verse.ModLoadFolders.LoadDataFromXmlCustom 读取 IfModActive，LoadFolder.ShouldLoad 按已启用的包 ID 选择目录。DefInjectionPackage 在找不到目标定义时可能记录翻译错误。将空天航母的两项定义与对应的中文 DefInjected 一起放进条件目录，避免只过滤研究条目后留下空前置载荷。航母载体追加补丁也在同一条件目录，TerraCarriers 已检查 ModsConfig.IsActive。

## V0.0.19 · GD-X09 轨道导弹库与编组自卫

2026-12-26，基线 1.7.5041 rev1065，ilspycmd 核对 IRBM.dll 与可选扩展，检查本地 XML。地面 Dialog_AssembleMissile 要求弹体、弹头研究非空且已完成，并按 compatibleWarheads 匹配。弹体有 stages 和 aaStages 两套独立飞行阶段，地球科技 S-500 的 40N6M 直接定义 aaStages，兼容弹头和 stages 来自父模板。冥王 IRBM_HADES 与 IRBM_Warhead_HADES 为普通战略流程，专用弹头造价包括 YQY_CollapseFluid。

Building_MissileSilo.RealLaunch 在加入世界前设置 isAntiAir 与 targetMissile 或 targetSatellite，PostAdd 调用 InitializeFlight，根据 AntiAirPayload 属性派生类型初始化弹道。原版 IsTargetInRange 对防空目标直接放行，由飞行过程判定能否追上。末日天穹的核防空载荷继承该属性。地球科技与末日天穹分别提供 SwarmAntiAirRegistry.Bind 和 BomberAntiAirRegistry.Bind，无需绑定地面建筑。外部丢锁与诱饵状态要在自卫复核时排除。

## V0.0.17 · GD-X07 造价与在轨维修

2026-12-26，本机 1.7.5041 rev1065。核对 Core Def、简中语言包与 IRBM.CompMissileAssembler。玻璃钢、铀、高级零部件、零部件对应 Plasteel、Uranium、ComponentSpacer、ComponentIndustrial。人格核心和轨道能量束靶向器分别为 AIPersonaCore、OrbitalTargeterPowerBeam。IRBM 装配合计弹体与载荷 costList，维修仅取载荷部分并剔除两件特殊物品。沿用 OrbitalSupply.Pay 的单基地信标扣料和失败回滚。

## V0.0.16 · GD-X06 轨迹与航空接口

基线 1.7.5041 rev1065。核对本机 IRBM.dll 与扩展 DLL、机巢源码和 XML。StrategicMissileWorldTargetOverlayManager 仅绘制带战略载荷的非防空弹，敌方需二级探测。IRBM_TargetVisualUtility.DrawTrajectoryCurve 在进度 0.99 停画。WorldObject_Missile.GetPositionAt(float) 可沿实际轨迹采样。未确认玩家遇到的缺线是否由载荷筛选引起。

YQYIRBMpack.BomberAntiAirFlight 命中后先 ReconMissionRegistry.ReportShotDown(bomber, killer) 再 Destroy。地球科技 2 的 Dialog_AircraftNest 从静态 CompAircraftNest.AllKinds 按 subfaction 选择机型，本机 22 项。使用 specialty、ability、swarmSize、assemblyTicks 和 Costs 构建界面。

## V0.0.15 · GD-X05 核弹识别、机群与空天航母

2026-12-25，1.7.5041 基线匹配。ilspycmd 核对 IRBM.MissileWarheadDef 无统一核标签，category 和 doomsdayAdvanceMinutes 不能区分所有核载荷。按本体、末日天穹、地球科技 2 的 Def 与中英文翻译核对具体弹头 ID，读取在途 MissileComp.warheadDef，排除 drill。

本机 LDR_Air.dll 及随附源码中 WorldObject_AircraftSwarm.TakeSwarmLoss(int) 返回是否还有幸存者。IRBM 适配器每次命中扣一架，全灭再 Destroy。InitSwarm(AircraftKindDef, int, PlanetTile, int, SecondaryMissileDef) 在入场前设置机型、数量、返航地、挂载与副武器。AircraftKindDef 提供 swarmWorldObjectDef、swarmSize、assemblyTicks 和 Costs。WorldObject.GetComponent(Type) 可取得 WorldObjectComp_AircraftSwarm。BeginReturn() 触发返航，私有 CompleteReturn() 通常调用 NestUtility.Refund 寻找地面机巢，再移除机群。仅对航母登记的在飞机群替换回收步骤。地球科技 2 研究为 LDR_AIR_CarrierDoctrine。

空战特殊路径经随附源码和 ilspycmd 核对。WorldObjectComp_AirBattle.Begin 与 TryJoin 将机群加入 SideOf(faction).groups 后移除原世界对象。AirBattleSide.ExposeData 读档时滤除 count 为零的组，RestoreGroup 为每个幸存组创建一个新机群。保存时须记录幸存组序号，战后重绑，不能按同一地块或相同机型猜测所属。

## V0.0.14 · GD-X01 正式高轨载荷

2026-12-25，1.7.5041 基线匹配。ilspycmd 复核 IRBM.Dialog_AssembleMissile。装配候选要求 researchPrerequisites 非空且全部完成，再按载体兼容列表取交集。因此保留 GD_Warhead_SyncProbe 和 GD_SyncProbe_Object 供读档，移除前者的研究前置和所有载体追加入口。地球科技 2 的补充列表也只使用四种正式载荷。核对本体、末日天穹、地球科技 2 本机研究 XML，IRBM 页第 1 行可放置 X=9、10、11 三个节点。

## V0.0.13 · GD-X01 发射地与转移

2026-12-25，基线脚本匹配。ilspycmd 核对 IRBM.Building_MissileSilo 在生成卫星时读取发射井 Thing.Tile，已生成建筑取 Map.Tile，即 MapInfo.parent.Tile。逆重飞船在不同地表地图落地后，发射井直接提供当地地块。WorldObjectsHolder.Add(WorldObject) 在 SpawnSetup 和 PostAdd 前就按层缓存对象，跨层投影必须在 Add 之前完成。RimWorld.OrbitLayer 的地块可用 Surface.FastTileFinder.Closest 按来源中心找最近地表地块，关闭通行性、生物群系及定居筛选。仅在收到轨道层的新验证星时查询，仍由 IRBM 判定能否发射。

WorldObject_Satellite.Tick 可覆写并需调用基类。GetFuturePosition(float) 的参数为未来游戏 Tick 数。Verse.TickManager.TicksGame 用于进度和冷却，GenDate.TicksPerDay 为 60000。

## V0.0.12 · GD-X01 定点验证

2026-12-25，本机 1.7.5041，基线脚本匹配。用 ilspycmd 核对 IRBM.dll 和 Assembly-CSharp.dll。发射井按 satelliteWorldObjectDef 创建卫星，先赋发射地块再 Add。WorldObject.Tile 由基类以 tile 保存，修改时更新地块索引。WorldGrid.GetTileCenter(PlanetTile) 取层内坐标。WorldObject_Satellite.DrawPos 可覆写，Draw 还沿径向叠加 drawAltitudeOffset。Tick 递增原生轨道角。非虚实例方法 GetFuturePosition(float) 独立算位置，反卫星导弹会调用它。

IRBM.AIFactionMissileUtility.IsSatelliteTargetable(WorldObject, WorldObject_Satellite) 是静态 bool。先检查发射点地平线，再按转轴和接近方向过滤。对定点星只保留同层及地平线判断。两处前缀须同时可用，普通卫星走原逻辑。定点复用原生 tile，不另存坐标。

## V0.0.11 · GD-X04 可选接口

2026-12-25，在本机 1.7.5041 用随附源码和 ilspycmd 复核。LDR_Air.WorldObject_AircraftSwarm 有 kindDef 和 swarmCount，YQYIRBMpack.WorldObject_StrategicBomber 有 airVehicleDef。LDR_Air_IRBM.SwarmAntiAirRegistry.TryGetTarget(WorldObject_Missile, out WorldObject) 与 YQYIRBMpack.BomberAntiAirRegistry.TryGetTarget(WorldObject_Missile, out WorldObject_StrategicBomber) 都是静态 bool。IRBM_AA_LostLock.LostLockStates.TryGet(WorldObject) 可只读取得 LostLockState 的 lost 和 externalTarget。兼容大修 DecoyOverhaul.IsBoundToDecoy(WorldObject) 返回 bool。均为可选接口，不写入其目标表。

地球科技 2 的东风 41A、41AG、51、51A、61A 继承 ICBM_DF_Late_define。按解析后的具体 Def 分别复制并追加载荷，避开修改父表。专用近防交叉火力与冥王标识见 [调研记录](IRBM_COMPATIBILITY.md)。

## V0.0.10 · 轨道装配与 IRBM 原生瞄准

2026-12-25，本机 1.7.5041，ilspycmd 定向核对 IRBM.dll 与 Assembly-CSharp.dll。Dialog_AssembleMissile 和 Dialog_LaunchConfig 均要求 List<Building_MissileSilo>。装配页按已完成的非空研究列表筛选弹体与弹头，有 compatibleWarheads 时取交集。按两份 costList 合并同类材料再乘批量。Building_OrbitalTradeBeacon.AllPowered 枚举殖民地通电信标。Thing.SplitOff 在拆出整堆时将原物品移出地图。

IRBM.IIRBMLauncher 可由非建筑实现。IRBM_TargetingUtility.StartStrategicTargeting 与 StartTacticalWorldTargeting 使用 launcher.DrawPos、LaunchSequenceEntry 和 QueuedTargets。选完调用 TargetNext，战术模式可切入已加载地图。用 CheckTargetingCanceled 回收取消的瞄准。RealLaunch 在把 WorldObject_Missile 加入世界前设置 MissileComp.bodyDef、warheadDef 和目标数据，PostAdd 据此初始化。cachedStartVec 不随原版 ExposeData 保存，卫星起点需另存。战术伤害上下文可从导弹本身读取阵营。卫星不是 Thing，launcher 保持空值，需实机复测子 Mod 的归属处理。

## V0.0.9 · 星球选图与轨道补给调研

2026-12-25，本机 1.7.5041，以 ilspycmd 定向核对。IRBM.WorldObject_Satellite.StartBombardmentTargeting 使用 RimWorld.WorldTargeter.BeginTargeting，允许选地块。优先取 GlobalTargetInfo.WorldObject 中的 MapParent，否则查 Find.WorldObjects.MapParentAt(target.Tile)。仅 HasMap 且非 IsPocketMap 时进入本地选点。回调返回 false 可继续选图。

轨道仓库只做可行性核对。TradeShip.ColonyThingsWillingToBuy 调用 TradeUtility.AllLaunchableThingsForTrade。该枚举按 Building_OrbitalTradeBeacon.AllPowered(map) 和 TradeableCells 找物品，去重并过滤可出售性。若需支持不可出售的配方材料，直接按通电信标格子去重筛选。TradeShip.GiveSoldThingToTrader 使用 SplitOff，但后续还会触发交易事件，装配不应模拟出售。IRBM.CompMissileAssembler.RecalculateMaterials 合并 MissileBodyDef 与 MissileWarheadDef 的 costList。FinishBatch 要求父对象是 Building_MissileSilo。该建筑的私有 RealLaunch 为 WorldObject_Missile.launcher 赋值 Thing，卫星是 WorldObject，不能直接赋给该字段。见 [GD-X03](EXTENSIONS.md)。

## V0.0.8 · 已加载地图与原版轨道效果

2026-12-24，本机 1.7.5041，用 ilspycmd 定向核对 IRBM.WorldObject_Satellite、CameraJumper、Targeter、GenDraw、Verb_PowerBeam、PowerBeam 和 Explosion。IRBM 轰击要求地图已加载且排除 IsPocketMap。可以通过 CameraJumper.TryJump(GlobalTargetInfo) 切入地图，在 Find.Targeter.BeginTargeting 的更新回调中绘制范围。原版轨道激光生成 ThingDefOf.PowerBeam，设 duration 为 600 后 StartStrike()，作用半径 15 格。GenExplosion.DoExplosion 的 overrideCells 会直接提供受影响格，调用方须裁掉地图外的格子。两条路径均可直接作用在地图上，无须生成 IRBM 在途对象。

## V0.0.7 · 武器与弹药规则

2026-12-24，本机 RimWorld 1.7 基线复查。用 ilspycmd 核对 Verse.Mod 的 GetSettings<T>()、SettingsCategory()、DoSettingsWindowContents(Rect)、ModSettings.ExposeData()、Listing_Standard.RadioButton。全局规则写入 Mod 设置，弹药和发射时限仍写入编组存档。IRBM.WorldObject_Satellite.Draw 可覆写，调用基类后绘制短时激光提示。WorldTargeter 沿用试验-33号的手动目标入口。保留旧在途弹 gdTarget 引用，另存反卫星目标。自动调度器候选集仍仅限 WorldObject_Missile。

## V0.0.6 · M4 自动拦截

2026-12-24 以 ilspycmd 核对本机 IRBM.dll。RadarUtility.CalculateIsMissileIncoming 涵盖所有玩家世界对象和有殖民者的地图，WorldObjectComp_Missile.IsIncoming 有缓存。设施策略需单独核对 targetMapParent、destinationTile、战略载荷 tileRadius 和 targetSatellite，防空弹不能用发射地块猜测目标。按发射方选择的两档均纳入防空弹。探测复用 RadarUtility.IsMissileDetected。

Building_MissileSilo.activeLaunches 和 siloCovers 是公共列表，读取 ActiveLaunch.targetMissile、SiloCoverStatus.targetOpen 与 intendedTarget 可在一次扫描中合并地面锁定。原版分散模式调用 CountActiveInterceptorsFor，既有后置补丁可同时计入穹顶锁定。WorldComponent.WorldComponentTick() 每 10 Tick 统一处理，不修改原生 CompTick。

## V0.0.5 · M4-5 试验-33号

本机 1.7 定向检查 IRBM.dll、Assembly-CSharp.dll 和 MissileDefs/MissileBody.xml。RimWorld.WorldTargeter.BeginTargeting 的 canTargetTiles 设为 false，可用 onUpdate 画圈和 extraLabelGetter 提示，点击回调返回 true 结束。GenDraw.DrawWorldLineBetween 用三参白线重载。WorldObject.DoTick 调用 protected virtual Tick()，WorldObjectsHolder 按对象副本遍历。WorldObject.ExposeData 用于保存飞行物和卫星状态。

原生 TickAntiAirMissile 在接触后按速度与目标属性再随机判定。六种本体 aaStages 累计加速项最高 0.00168 × R，初始化速度 0.001 世界单位每 Tick。该项是定义对照值，不能直接当作所有情况下的实测极速。独立世界对象可避开原生命中抽签和 CompTick 修改，需向 Building_MissileSilo.CountActiveInterceptorsFor(WorldObject_Missile) 的结果补入仍有效的自有拦截弹。本体已经统计原有防空弹、活动发射与井盖。

## 2026-12-24 · V0.0.4 全域预警（优先于旧模板）

用 ilspycmd 定向核对本机 1.7 IRBM.dll 和 Assembly-CSharp.dll。WorldObject_Missile 与 WorldObject_Satellite 的绘制不依赖雷达。非开发模式下 AI 导弹 Label 识别门槛为 2，FullDisplayName 可供已识别列表读弹体和载荷。RadarUtility.IsMissileDetected(WorldObject_Missile, out int) 排除己方，地面探测用三维距离。见 [覆盖计算](COVERAGE.md)。来袭警报约 20 Tick 刷新，导弹检查文本约 30 Tick 刷新，过境提醒额外要求活跃雷达开启过境显示。发射井和近防也消费探测结果。

WorldObject.PostAdd()/PostRemove() 维护预警星引用，WorldComponent.FinalizeInit(bool fromLoad) 重新索引，WorldObjectsHolder.Contains 用哈希集合。只在世界初始化和打开目标菜单时枚举 AllWorldObjects。无新增持久字段。Harmony 后置参数依次为 WorldObject_Missile __0、ref int __1、ref bool __result。

## 2026-12-23 复核与勘误（优先于下方历史模板）

### V0.0.3 · 末日天穹与单星

本机工坊 3722200231（yqy0317.irbmhe）从根目录 Defs/MissileBody.xml 提供 IRBM_Dnepr、IRBM_YQY_Starship、IRBM_R_36M2、IRBM_RS_28，尺寸依次 3、5、3、3，均直接定义 compatibleWarheads。前两项依赖 IRBM_LaunchVehicle，后两项依赖 IRBM_UltraLongRangeTransport。Defs/YQY_CIWS.xml 的 IRBM_MissileSilo_fivesize 提供 5 号井管。扩展未启用时只匹配四种本体载具。1.7 的 Verse.PatchOperationAdd.ApplyWorker 遍历所有匹配节点，逐个追加 value 子项；无匹配时返回 false。每种载荷独立匹配，避免部分已有选项引起重复。

本体和本机扩展的 IRBM 科技页 (9,1)、(10,1) 无上游项目，分别用于轨道拦截技术准备与原 GD_RimDomeProject。新增两种 WorldObjectDef 共用 IRBM.WorldObject_Satellite 派生类，保留原生轨道、存档和单次击毁。仅 CombatGroup 有群体耐久。下方为旧版记录。

### V0.0.2 载具与研究复核 · 2026-12-24

本机 IRBM 1.7 的 MissileBody.xml 中，IRBM_DF_61、IRBM_LGM_25C、IRBM_DF_5、IRBM_LGM_118 均直接含 compatibleWarheads。弹体 size 依次为 2、2、3、3。装配菜单同时检查空井管、弹体科技、载荷科技及兼容表。为便于从 V0.0.1 覆盖升级，四项继续共用 Patches/DF61.xml。

ResearchProjects_IRBM.xml 的 IRBM_OrbitalStrike 位于 IRBM 页 (8,1)，使用 HiTechResearchBench 和 MultiAnalyzer。新 GD_RimDomeProject 直接接在其后 (9,1)，其余科技关系保持原样。保留 GD_CombatGroup_Object、GD_Warhead_CombatGroup 和 gdRemainingMembers。以下为旧版本历史。

### V0.0.1 工程核查 · 1.7.5041 与 IRBM 2782A71F1051

- 本体 RealLaunch 在遇到 WorldObjectCompProperties_SatellitePayload 时以 satelliteWorldObjectDef 创建 WorldObject_Satellite，赋发射井地块和阵营后加入世界。DF-61 自有 compatibleWarheads，所需科技 IRBM_UltimateDelivery。载荷沿用 IRBM_OrbitalStrike。核查目标仅限本体 DF-61。
- WorldObject.Label 可重写，ID 区分各群。GetGizmos 的卫星基类自带直接销毁按钮，群组使用带确认的独立退役命令。Verse.Dialog_MessageBox.CreateConfirmation 支持 destructive 参数。复用 base.ExposeData() 后保存成员数。
- ILSpy 查看成功分支。TickAntiAirMissile 在卫星通知前以 ldloc.2 / isinst WorldObject_Satellite 取目标，同一局部随后调用 WorldObject.Destroy。普通与行星级 InterceptionSuccess 分别以 ldarg.1 / isinst WorldObject_Satellite 或 WorldObject 进入相关路径。只在该片段前追加一次判定。非致命跳到目标 Destroy 之后，保留后续清理。致命仍走原分支。启动严格匹配通知键、目标类型与销毁调用，未匹配须输出明确警告。

### 2026-12-24 补核 · 卫星群受损与大范围覆盖

本机 1.7 基线指纹未变。以下为 ILSpy 定向复核，未运行游戏。原版行为与待实现的金穹规则分开记录。

| 目标 | 已查明的行为 | 影响 |
| --- | --- | --- |
| RimWorld.Planet.WorldObject 与 IRBM.WorldObject_Satellite | 这条卫星路径未见可直接修改的 HitPoints 或伤害扣减。WorldObject.Destroy() 为虚方法。卫星手动销毁按钮也调用 Destroy()。 | 需自存剩余成员数。不能把每次 Destroy 当命中，否则退役和清理也会扣一格。 |
| IRBM.WorldObjectComp_Missile.TickAntiAirMissile() | 命中玩家卫星时先发 LetterLabelSatelliteDestroyed 信件，再销毁目标，之后处理拦截弹自身移除。 | 对金穹群只在成功分支结算。未耗尽时改为受损提示，仍须让原弹正常退出。不得逐 Tick 扫描或直接跳过整段制导。 |
| IRBM.Building_CIWS.InterceptionSuccess(ILoadReferenceable target) 和 IRBM.Building_CIWS_Planetary 的同签名重写 | 两者均存在先发 MessageSatelliteDestroyedByCIWS 再销毁目标的分支，行星级有独立实现和基类回退。 | 两条路径都要覆盖。保留原本的目标清理，防止派生类回退时扣两次。 |
| IRBM17 的 Interception.ResolveTarget 与工坊 3860963583 | 前者对非 Thing 放行。后者以 IsInstanceOfType 识别卫星，普通近防的成功 Postfix 跳过卫星，行星级 Prefix 仍有目标许可判断。 | 只处理确实通过其他补丁的成功结算，不将请求或被否决的前缀算作命中。 |
| WorldObject_Satellite.StartBombardmentTargeting() | 所查世界选图入口检查目标有效性、MapParent.HasMap 和非 IsPocketMap，未发现以卫星当前位置为中心的距离上限。 | 可借鉴其远距离选图体验，不能据此推断已有天基拦截或无限侦察。 |
| 存档 | 卫星覆盖 public override void ExposeData()。Verse.Scribe_Values.Look<T>(ref T value, string label, T defaultValue = default(T), bool forceSave = false) 可存整数。 | 仅卫星群调用基类后保存剩余成员数。旧档缺字段使用初始容量。 |

补丁方案待验证。只针对确认的成功分支且仅处理金穹群，必须一起处理通知与销毁。若上游变化导致无法确认分支，保留本体行为并提示兼容问题。不要改写所有 WorldObject 的移除逻辑。参见 [受损规则](DESIGN.md#卫星群耐久与覆盖)。

### 补核 · 轨道、载具与跨框架引用

- 本机 1.7/Defs/MissileDefs/MissileWorldObject.xml 的侦察、能量束、轰炸、牵引四个 Def 均使用同一个 IRBM.WorldObject_Satellite。用 ILSpy 9.1 复查其 PostAdd、Tick、DrawPos 和 GetFuturePosition。新星高度随机为 45–55 游戏单位，轨道轴随机，角度持续增加。未见玩家可选的高轨档、地表定点或同步轨道模式。XML 的绘制高度不能用于锁定地表位置。
- GetFuturePosition(float) 为非虚方法，WorldObjectComp_Missile 的反卫星逻辑会调用它。仅固定图标或在子类隐藏同名方法会使预测与显示脱节。首版复用本体运动。
- 本体 MissileBody.xml 中 IRBM_DF_61 的 size=2，直接含 compatibleWarheads，没有原生卫星载荷。IRBM_DF_5 与 IRBM_LGM_118 为 size=3，已经能带本体侦察等卫星。按 defName 选载具，别按名称推断 size。
- 工坊 3843324941《地球科技 2》包 ID 为 nekotee.irbmldr2。1.7/Defs/MissileDefs/MissileBody_China.xml 中 IRBM_DF61A 继承 ICBM_DF_Late_define 的 size=4 和载荷表，子节点没有自己的 compatibleWarheads，父表未列卫星。不能直接照抄第 6.3 节 XPath 或改共享父项。可选适配需验证继承合并后仅该型号新增选项，保留原载荷，检查井体尺寸与装填。
- 上述为安装目录的静态定义，尚未核查游戏内最终合并表。卫星载荷通过原生发射井创建世界对象，打击按钮仍按 defName 区分。新对象不会自动得到本体轰炸按钮。
- SDK 10.0.405 已编译通过 tools/CompatibilityProbe，两个卫星派生类和一个雷达派生类均可编译。未加载游戏，未验证 Harmony 3、XML 或实机行为。

本节为本次只读核验。下方第 1–6 节保留项目提供的历史记录和示例，未逐条复测。若有出入，以同版本实测和本节勘误为准。更换版本先运行 [环境检查](../tools/Check-Baseline.ps1)，更新差异及证据。

| 证据 | 结论 | 开发影响 |
| --- | --- | --- |
| Version.txt、RimWorld.runtimeconfig.json、About.xml、LoadFolders.xml | 1.7.5041 rev1065，net10.0。工坊 3854506822 为 kazepsi.irbm，加载 1.7。Harmony 2009463077 的 About 版本为 3.0.5.0，1.7 下 0Harmony.dll 文件版本 3.0.0.0。 | 使用 1.7 目录里的 Harmony 3。第 5 节的 Harmony 2.x 注释和模板不作为编译依据。 |
| 程序集 TFM 标记 | Assembly-CSharp.dll、IRBM17.dll、1.7 的 0Harmony.dll 为 .NETCoreApp v10.0，IRBM.dll 为 .NETFramework v4.8。 | 新项目按 net10.0 规划，采用 IRBM.dll 编译引用加私有成员反射。第 5 节完全反射仅供参考，不能替代卫星继承试验。 |
| ILSpy 9.1 定向检查 IRBM.dll | WorldObject_Missile.MissileComp 是只读属性。WorldObject_Satellite 重写了 GetGizmos、GetInspectString、PostAdd、PostRemove、ExposeData，按钮按四个本体 defName 区分。 | 自有卫星需要自定义操作和说明，保留基类生命周期。 |
| 同上，目标方法 | `public static bool RadarUtility.IsMissileDetected(WorldObject_Missile missile, out int level)`，`private int Building_MissileSilo.CountActiveInterceptorsFor(WorldObject_Missile target)`。 | 补丁探针分别核实 out 等级、布尔结果、整型计数。井盖目标会参与占用，不能只数飞行中的对象。 |
| 同上，雷达与警报 | GetActiveRadars 从玩家家园的殖民者建筑筛选雷达子类，电力组件缺失也可能通过。Alert_MissilePassingBy 还检查 showPassingMissiles。 | 站点显式安装电力组件并验证开关。仅补探测返回值不能保证触发过境提醒。 |
| 本体 XML 精确节点检查 | 两项前置研究存在，IRBM_DF_5 与 IRBM_LGM_118 均有 compatibleWarheads 节点。 | 仅确认目标存在。需要实测补丁合并、发射和读档。 |

**待实机验证**　框架混用、Harmony 3 注入、继承卫星的反卫星识别、雷达子类在零普通雷达下的表现、地图分层和读档。示例中的数值、贴图路径和科技树坐标未冻结。下文对 Destroy 的判断仍需用 T08 验证与其他补丁共存的行为。

---

## 1. 包信息与程序集入口

### 1.1 本体元数据（实测 `3854506822/About/About.xml` & `LoadFolders.xml`）
- **Mod 名称**：`[1.7]InterRim Ballistic Missile (Unofficial Fork)`
- **精确 `packageId`**：`kazepsi.irbm`
- **`supportedVersions`**：仅 `<li>1.7</li>`
- **`loadAfter`**：`brrainz.harmony`、`Ludeon.RimWorld`、`Nebulae.SimplyMoreRoofs.TempFix`、`sleepycot.wingsofdemocracy`（未声明 `<modDependencies>`，但运行时强依赖 Harmony）
- **版本加载（`LoadFolders.xml` -> `<v1.7>`）**：加载 `1.7`，并按 `IfModActive` 加载 `Anomaly`、`Biotech`、`Odyssey`、`ancot.milirarace` 的本地化目录。
- **子 Mod `About.xml` 推荐配置**：`<supportedVersions><li>1.7</li></supportedVersions>`，`<loadAfter>` 至少包含 `brrainz.harmony`、`Ludeon.RimWorld`、`kazepsi.irbm`（如需兼容近防解限可补充 `local.irbm.ciwsunlock`）。

### 1.2 实际加载的程序集与初始化入口（`1.7/Assemblies/`）
| DLL 文件 | 根命名空间 | Mod / Harmony 初始化入口 | 核心职责 |
| :--- | :--- | :--- | :--- |
| `IRBM.dll` | `IRBM` | `public class IRBM_Mod : Mod`；`[StaticConstructorOnStartup] public static class HarmonyPatches` | 静态构造执行 `new Harmony("com.irbm.patch").PatchAll()`；`public static IRBM_Settings IRBM_Mod.settings` 存储 AI 事件与全局开关。 |
| `IRBM17.dll` | `IRBM17` | `public sealed class CompatibilityMod : Mod`；`[StaticConstructorOnStartup] internal static class Compatibility` | 1.7 兼容层，静态构造通过 `AccessTools.TypeByName` 查找 `IRBM.Building_CIWS`/`Building_MissileSilo`，以 `new Harmony("kazepsi.irbm.compat17")` 安装 `SatelliteDefense`、`Interception`、`WorldObjectIndex`、`UFShield`、`RenderingCompatibility`、`SettingsInterface` 等补丁。 |

- **参考子 Mod（`3860963583`）**：`packageId`=`local.irbm.ciwsunlock`，DLL 为 `Assemblies/IRBM_CIWS_Unlock.dll`，命名空间 `IRBM_CIWS_Unlock`，在 `IrbmCiwsUnlockMod` 构造中创建 `new Harmony("local.irbm.ciwsunlock")` 并经 `Patcher.Apply` 纯反射挂载 6 处补丁。

---

## 2. 飞行导弹与弹头数据模型

### 2.1 世界地图核心类（RimWorld 1.7 均采用 `PlanetTile`）
**`public class IRBM.WorldObject_Missile : RimWorld.Planet.WorldObject`**（`WorldObjectDef`: `IRBM_Missile_Object`，`useDynamicDrawer=true`，`VisibleInBackground => true`）
- **起终点与归属**：`public Thing launcher`、`public int sourceTileID`、`public PlanetTile initialTile`、`public PlanetTile destinationTile`、`public IntVec3 targetCell`、`public Pawn targetPawn`、`public MapParent targetMapParent`、`public string customLabel`。
- **空间坐标与缓存**：`public Vector3 cachedStartVec`、`cachedEndVec`、`targetVec`、`public float cachedSphericalDistance`、`heightDiff`；`private Vector3 cachedDrawPos`、`private int lastDrawPosTick`；`public float TotalSphericalDistance`（懒初始化属性）。
- **防空与识别标记**：`public bool isAIFactionMissile`、`public bool isAntiAir`、`public WorldObject_Missile targetMissile`、`public WorldObject_Satellite targetSatellite`、`public WorldObjectComp_Missile MissileComp`。
- **关键方法**：
  - `public override Vector3 DrawPos`：防空模式返回 `MissileComp.currentPosition`；弹道模式按 `MissileComp.progress` 调 `GetPositionAt(p)`（同 Tick 缓存）。
  - `public override string Label`：敌方 AI 导弹在非 DevMode 下，仅当 `RadarUtility.IsMissileDetected(this, out level)` 且 `level >= 2` 才显示真实型号，否则返回 `"???"`。
  - `public Vector3 GetPositionAt(float p)`：球面 `Vector3.Slerp` 插值并叠加径向高度 `bodyDef.EvaluateHeight(p, TotalSphericalDistance, rangeRatio) * |cachedStartVec|`。
  - `public override void PostAdd()`：记录 `initialTile`，计算 3D 射程比 `rangeRatio`，调用 `MissileComp.InitializeFlight(...)`。
  - `public void OnArrived()`：仅在到达终点触发；更新活体 `targetPawn` 落点，调用 `private void TriggerPayloads(PlanetTile, IntVec3)`（遍历 `IMissilePayload.OnImpact` 并按 `clusterCount` 随机散布子爆），最后调用 `Destroy()`。

**`public class IRBM.WorldObjectComp_Missile : RimWorld.Planet.WorldObjectComp`**
- **弹体/飞行状态**：`public MissileBodyDef bodyDef`、`public MissileWarheadDef warheadDef`、`public float currentSpeed`、`progress`、`distanceTraveled`、`rangeRatio`、`public int currentStageIndex`、`assignedInterceptors`、`stageTicks`、`postStartTicks`。
- **防空制导状态**：`public bool isAntiAirMode`、`hasSecondIgnition`、`public Vector3 currentPosition`、`currentVelocity`、`private Vector3 lastPip`。
- **内部预计算**：`private bool? cachedIsIncoming`、`private float totalArcLength`、`sphericalDistance`、`private float[] arcLengthTable`（101 点弧长表）、`stageEndDistances`、`scaledAccelerations`。
- **关键属性/方法**：
  - `public bool IsIncoming`：懒加载调用 `RadarUtility.CalculateIsMissileIncoming`（落点距己方 WorldObject 或玩家/殖民者地图 `<= 0.5 * AvgTileSize`，战略弹按 `tileRadius * 0.5`）。
  - `public MissileStage CurrentStage`：按 `isAntiAirMode` 取 `bodyDef.aaStages[idx]` 或 `bodyDef.stages[idx]`。
  - `public float GetStealthMultiplier()`：按距地表高度 `alt = max(0, |DrawPos| - Surface.Radius)` 计算低空衰减（非玩家 `1 - 0.25*e^(-0.02*alt)`）再乘 `bodyDef.radarSignalSize`。
  - `public Vector3 GetFuturePosition(float futureTicks)`：用当前速度与当前段缩放加速度积分预测未来 3D 球面位置。
  - `public override void CompTick()`：每 Tick 推进；`isAntiAirMode` 走 `private void TickAntiAirMissile()`；弹道模式按最多 10 次子步跨段积分 `distanceTraveled`/`currentSpeed`，调用 `private void UpdateProgress()`，达 `progress >= 1f` 时触发 `OnArrived()`。

### 2.2 弹体、弹头与高超音速/局部地图表征
- **`public class IRBM.MissileBodyDef : Verse.Def`**：`public int size`、`public float minRange/maxRange`、`public TechLevel techLevel`、`public bool aiCanUse/landLaunched/submarineLaunched/airLaunched`、`public float trajectoryA/trajectoryB/trajectoryC`、`public float radarSignalSize`、`public float interceptionMultiplier`、`public float maxOverload`、`public float dragAcceleration`、`public List<MissileStage> stages`（`label`/`acceleration`/`endProgress`）、`public List<AAStageBase> aaStages`（`AAStageStart`/`AAStageTerminal`，含 `public int durationTicks`）、`public WorldObjectDef worldObjectDef`。
  - **高超音速/变轨识别**：源码**无**专门的 `isHypersonic`/`canManeuver` 布尔字段；滑翔/高超弹体通过 `trajectoryB/C`（`EvaluateHeight(x, distScale, rangeRatio)`）、多段 `stages`（如 `IRBM_DF_26`/`IRBM_JL_3` 的 `Main Boost -> Shut Down -> Drop -> Glide -> Re-entry`）、低 `radarSignalSize` 及低 `interceptionMultiplier`（如 `0.25`/`0.1`）体现。
  - **多段反导阶段切分**：可结合 `progress`、`CurrentStage.label` 与瞬时高度 `|DrawPos| - Find.WorldGrid.Surface.Radius` 划分助推段、中段、再入段。
- **`public class IRBM.MissileWarheadDef : Verse.Def`**：`public string category`（`"Tactical"`/`"Strategic"`/`"AntiAir"`/`"Satellite"`）、`public List<WorldObjectCompProperties> payloadComps`、`public bool drill`、`public int clusterCount`、`public float clusterScatterRange`、`public int maxChainDepth`、`public float doomsdayAdvanceMinutes`。`ResolveReferences()` 强制禁止同一弹头混装不同载荷类别。
- **局部地图表现**：仅发射井升空期通过 `IRBM.ActiveLaunch` + `IRBM.MissileLaunchMapComponent`（`MapComponentTick`/`MapComponentUpdate`）在局部地图绘制出井与加速爬升（持续 `emergenceTicks + accelerationTicks`）；期间大地图**尚无** `WorldObject_Missile`。飞行中段与末端在局部地图无实体导弹（仅 `MissileTargetOverlayManager` 绘制地面落点锁定框），撞击直接由 `OnArrived()` 结算。

### 2.3 标准被拦截与安全销毁签名
- **标准销毁方法**：`public virtual void RimWorld.Planet.WorldObject.Destroy()`（`WorldObject_Missile` 未重写，实测 1.7 `Assembly-CSharp.dll`）。
- **防误爆机理**：`Destroy()` 仅执行 `Find.WorldObjects.Remove(this)`、置 `destroyed = true`、通知 `FactionManager` 并调用各组件 `PostDestroy()`，**完全不会触发 `OnArrived()` 或 `IMissilePayload.OnImpact()`**，可彻底避免拦截时误引爆战术/战略核弹头。
- **防空引用守则**：
  1. 调用前务必检查 `if (missile != null && !missile.Destroyed) missile.Destroy();`（二次销毁会刷 `Log.Error`）。
  2. 追踪该导弹的防空弹在下一 Tick `TickAntiAirMissile()` 会检测 `Destroyed` 自动自毁；发射井 `siloCovers[i].intendedTarget` 与 CIWS `currentTarget`/`forcedWorldTarget` 均判空/判 `Destroyed` 自动释放。
  3. `WorldObjectComp_Missile.assignedInterceptors` 仅由 AI 防空（`AIFactionMissileUtility.LaunchMissile`）递增且中途不递减，但不影响玩家侧安全销毁。

---

## 3. 卫星、轨道系统与反卫星（ASAT）机制

### 3.1 卫星发射与入轨流程
1. **玩家发射井**：`Building_MissileSilo.TargetNextMissile()` 识别 `LaunchSequenceEntry.IsSatellite` 后跳过大地图选点，直接以发射井所在 `Tile` 入队；完成局部升空动画后，`private void RealLaunch(ActiveLaunch)` 检测到 `WorldObjectCompProperties_SatellitePayload`，直接 `WorldObjectMaker.MakeWorldObject(payload.satelliteWorldObjectDef)` + `Find.WorldObjects.Add(sat)` 入轨。
   - **架构注意**：卫星入轨**不会**生成过渡态的 `WorldObject_Missile`，因此原生不存在“入轨助推段拦卫星”；若需做入轨期拦截博弈，需在 `Building_MissileSilo.Launch`/`RealLaunch` 侧扩展 `[需自行设计]`。
2. **AI 阵营发射**：`IncidentWorker_AIFactionReconSatellite.TryExecuteWorker` 直接在选定 `launchTile` 生成 `IRBM_ReconSatellite_Object`（上限由 `AIFactionMissileUtility.GetSatelliteLimit` 控制：TechLevel `>=6` 为 3 颗，`>=5` 为 1 颗）。

### 3.2 在轨对象、管理器与 1.7 大地图渲染
**`public class IRBM.WorldObject_Satellite : RimWorld.Planet.WorldObject`**（`WorldObject_ReconSatellite` 为 `[Obsolete]` 子类）
- **轨道字段**：`public const float BaseSpeedFactor = 3f`、`private float orbitHeight`（`PostAdd` 随机 `45f~55f`）、`private Vector3 planarOffset`、`private Vector3 initialPosition`、`public Vector3 orbitAxis`、`public float orbitAngle`、`public PlanetTile observedTile`、`public int lastBeamUsedTick / lastBombardmentUsedTick / lastTractorUsedTick`。
- **轨道推进与预测**：`protected override void Tick()` 每 Tick 推进 `orbitAngle += 3f / (Find.WorldGrid.AverageTileSize * 100f + orbitHeight)`（满 360° 归零）；`DrawPos` 为 `Quaternion.AngleAxis(orbitAngle, orbitAxis) * initialPosition`；`public Vector3 GetFuturePosition(float futureTicks)` 供防空弹提前量计算。
- **在轨管理器**：`public class IRBM.SatelliteRegistry : WorldComponent`（`public static SatelliteRegistry Instance`、`private Dictionary<int, int> observedTileCounts`、`Register/Unregister/IsTileObserved`）配合 `IRBM.SatelliteLogic.ShouldKeepMap(MapParent)` 与 `WorldObject_ObservedArea` 保持侦察地图不卸载；卫星移除时 `PostRemove()` 自动调用 `private void StopObservation()`。
- **大地图图标与轨道渲染（含 1.7 基类核对）**：
  - IRBM 卫星与导弹**未使用** `WorldDrawLayer`，而是通过 `useDynamicDrawer=true`、`VisibleInBackground => true` 在 `public override void Draw()` 中调用 `WorldRendererUtility.DrawQuadTangentialToPlanet(DrawPos, scale * avgTileSize, DrawAltitude + offset, Material)`；弹道线与锁敌环在 `StrategicMissileWorldTargetOverlayManager`（`WorldComponent.WorldComponentUpdate()`）中使用 `Graphics.DrawMesh(..., WorldCameraManager.WorldLayer, ...)` 绘制。
  - RimWorld 1.7 基类实测签名：`WorldComponent` 含 `WorldComponentTick()`、`WorldComponentUpdate()`、`WorldComponentOnGUI()`、`FinalizeInit(bool fromLoad)`；`WorldDrawLayer` 含 `public PlanetLayer planetLayer`、`public override IEnumerable Regenerate()`。**1.7 渲染避坑**：`GenDraw.DrawWorldLineBetween(from, to, null, width)` 传 `null` 材质在 1.7 会失效，须改用 3 参重载 `DrawWorldLineBetween(from, to, width)` 或传入有效 `Material`（见 `IRBM17.TargetingPreviews`）。
  - **子类化注意**：`WorldObject_Satellite.GetGizmos()` 硬编码判断 4 个 `defName`（`IRBM_ReconSatellite_Object` / `IRBM_EnergyBeamSatellite_Object` / `IRBM_BombardmentSatellite_Object` / `IRBM_TractorSatellite_Object`）；金穹新增卫星若继承 `WorldObject_Satellite`，需重写 `GetGizmos()` 与 `GetInspectString()`。
  - **`[未找到/需实测]` 多行星层（Odyssey 轨道层）兼容**：`WorldObject_Satellite.PostAdd()` 与 `Tick()` 仍基于主星球 `Find.WorldGrid.GetTileCenter(base.Tile)` 与 `AverageTileSize` 旋转，在 Odyssey 太空层部署或拦截时的坐标表现需进游戏实测。

### 3.3 1.7 分支反卫星（ASAT）与轨道拦截机制
1. **1.7 发射井自动反卫星（`IRBM17.SatelliteDefense` + `IRBM17.SatelliteDefenseSettings`）**：
   - `1.7/Patches/SatelliteDefense.xml` 向所有 `IRBM.Building_MissileSilo` 注入 `IRBM17.SatelliteDefenseSettings`（`internal bool Enabled`、`WorldObject Target`、`int Tube`）；`IRBM17.SettingsInterface` 用 Transpiler 向 `Dialog_AutoAntiAirConfig` 添加勾选框并将自动防空距离上限由 300 扩至 600。
   - 挂 Postfix `SatelliteDefense.Scan` 到 `Building_MissileSilo.TickAutoAntiAir`（每 10 Tick）：
     1. 经 `IRBM17.WorldObjectIndex.Satellites(Find.WorldObjects.AllWorldObjects)`（监听 `List<WorldObject>._version` 缓存所有 `WorldObject_Satellite`）检索敌对卫星（`Spawned && !Destroyed && Tile.Valid && HostileTo`）。
     2. 计算距离 `(sat.DrawPos - silo.Map.Parent.DrawPos).magnitude / AverageTileSize <= aaMaxRange`，并用 `IsEngaged(sat, silo)` 过滤已被飞行中防空弹、其他井 `SatelliteDefenseSettings.Target` 或 `ActiveLaunch.targetSatellite` 锁定的卫星。
     3. 挑选载有 `WorldObjectCompProperties_AntiAirPayload` 的空井管开盖（`siloCovers[tube].targetOpen = true`），待 `openProgress >= 0.99f` 后反射调用私有 `Building_MissileSilo.Launch(..., targetSatellite: target)`。
2. **反导导弹追击卫星（`WorldObjectComp_Missile.TickAntiAirMissile`）**：
   - 锁定 `targetMissile ?? targetSatellite`，调用 `targetSatellite.GetFuturePosition(futureTicks)` 做 4 次迭代提前量（PIP）求解；引爆距离 `averageTileSize * 0.8f`（导弹为 `0.5f`），命中率 `Clamp01(interceptionEfficiency * (v_aa / 0.0001f))`（近乎必中），命中后发 `LetterDefOf.ThreatSmall` 并调用 `worldObject.Destroy()`。
3. **AI 阵营主动反卫星（`IncidentWorker_AIFactionSatelliteStrike`）**：
   - 由 `IRBM_IncidentEngine` 调度（受 180,000 Tick 初始化保护与 350,000 财富门槛限制，核战/强制除外）。
   - 调用 `AIFactionMissileUtility.FindHostileSatellites(faction)` 获取所有敌对 `WorldObject_Satellite`，经 `IsSatelliteTargetable(launchSite, sat)` 判定几何过顶（地平线上方 `Dot>=0`、非极区盲区 `|Dot(baseNorm, axisNorm)|<=0.85`、正在接近 `Dot(satNorm, Cross(baseNorm, axisNorm))>0.1`），玩家卫星选中权重 ×2，调用 `AIFactionMissileUtility.LaunchMissile(..., targetSatellite: sat)`。
4. **近防/巨石阵反卫星**：`Building_CIWS` 仅允许手动强攻卫星（`forcedWorldTarget == sat`）；脉冲炮 `TryExecutePulseInterception()` 对 `WorldObject_Satellite` 免掷骰必定命中并 `Destroy()`。
- **ASAT 博弈关键结论**：金穹卫星若**继承 `IRBM.WorldObject_Satellite`**，将天然参与 AI ASAT、1.7 自动反卫星与玩家手动反卫星；若不继承以追求零硬依赖，则上述全部检索均无法识别该卫星 `[未找到/需实测：无硬依赖模式下需补丁 FindHostileSatellites、WorldObjectIndex 及 TickAntiAirMissile]`。

---

## 4. 现有反导拦截管线与防冲突要点

### 4.1 完整反导调用链（玩家 + AI）
```text
[1. 雷达预警] Building_AntiMissileRadar (RadarExtension: detectionRange, detectionLevel)
   └─ RadarUtility.GetActiveRadars() [每 Tick 缓存：仅 IsPlayerHome 且通电]
   └─ RadarUtility.IsMissileDetected(missile, out int level)
        └─ 条件: Faction != OfPlayer && |missile.DrawPos - radar.Map.Parent.DrawPos| <= range * AvgTileSize * GetStealthMultiplier()
        └─ 消费方: Alert_MissileIncoming(20t缓存/自动暂停)、Alert_MissilePassingBy、Label显名(level>=2)、
                  StrategicMissileWorldTargetOverlayManager(level>=2)、MissileTargetOverlayManager(level>=2)、
                  Building_MissileSilo.TickAutoAntiAir、Building_CIWS.FindBestTarget/IsTargetValid

[2. 发射井防空] Building_MissileSilo.Tick() --(每10t)--> TickAutoAntiAir()
   └─ GetBestAATarget(ignoreCD) [WorldObjectIndex Transpiler 加速]
        └─ 过滤: 非己方 && !isAntiAir && IsMissileDetected && (IsIncoming || aaInterceptNonIncoming) && 距离<=aaMaxRange && progress>=aaMinProgress
        └─ AAMode.Saturated: 随机选目标，冷却 aaSaturatedInterval
        └─ AAMode.Distributed: CountActiveInterceptorsFor(m) < aaDistributedCount && IsEligibleToIntercept(最近 topN 井)
   └─ 开盖(siloCovers[i].intendedTarget = m) -> 满开后 Launch() -> RealLaunch() -> AA WorldObject_Missile
   └─ TickAntiAirMissile() 追击并结算 -> [Postfix] IRBM17.SatelliteDefense.Scan() 自动反卫星

[3. 末端近防] Building_CIWS.Tick() -> DoInterceptionCheck()
   └─ FindBestTarget(): 顺序 Skyfaller -> Overhead Projectile -> WorldObject_Missile(IsIncoming && IsMissileDetected)
   └─ 常规CIWS: 每 Tick 掷骰 Rand.Value < interceptionEfficiency -> InterceptionSuccess() -> Destroy()
   └─ 脉冲炮/巨石阵: 转向角差<1° && ticksUntilPulse<=0 -> TryExecutePulseInterception() -> InterceptionSuccess() -> Destroy()

[4. AI 阵营反导] IRBM_IncidentEngine.GameComponentTick() --(每60t)--> AIFactionMissileUtility.UpdateAIAntiAir()
   └─ 过滤: progress >= 0.1f && assignedInterceptors < 1 && 航向点积>=0.5 && 距离<=AI雷达射程*Stealth && CanBaseLaunchAA
```

**核心拦截判定逻辑（`WorldObjectComp_Missile.TickAntiAirMissile` 简化）**：
```csharp
float triggerDist = (target is WorldObject_Satellite) ? avgTileSize * 0.8f : avgTileSize * 0.5f;
if (dist < triggerDist) {
    float targetSpeed = (targetComp != null) ? targetComp.currentSpeed * surfaceRadius : 0.0001f;
    float chance = aaProps.interceptionEfficiency * (mySpeed / Mathf.Max(targetSpeed, 0.0001f));
    if (target is WorldObject_Missile tm && tm.MissileComp?.bodyDef != null)
        chance *= tm.MissileComp.bodyDef.interceptionMultiplier;
    if (Rand.Value < Mathf.Clamp01(chance)) target.Destroy(); // 安全销毁，不触发 OnArrived
    selfMissile.Destroy(); // 无论成败拦截弹自毁
}
```

### 4.2 1.7 退让机制与防重复锁敌要点（参考 `IRBM17` & `3860963583`）
- **`IRBM17.dll` 已有占位**：
  - `IRBM17.Interception` 以 `Normal(400)` 补丁 `Building_CIWS.IsTargetValid`、`FindBestTarget`、`InterceptionSuccess`，接管本地 `DropPodIncoming`、`MeteoriteIncoming`、`MeteoriteCraterIncoming`、`PLAMilira_Plane`。
  - `IRBM17.WorldObjectIndex` 用 Transpiler 替换 `Building_CIWS.FindBestTarget` 与 `Building_MissileSilo.GetBestAATarget` 中的 `OfType<WorldObject_Missile>()`。
- **`3860963583`（`IRBM_CIWS_Unlock`）退让范式**：
  - 启动检测 `IRBM17.Compatibility` 是否存在；`IsTargetValid` Prefix 优先级设为 `High(600)` 高于 IRBM17 的 `Normal(400)`，但遇到 `IsIrbm17HandledThing(t)` 直接 `return true;` 放行给 IRBM17 裁决。
  - `IRBM_TargetingUtility.ChoseAntiAirTarget` Prefix 优先级设为 `First(800)` 以抢先于 LDR Air 的防空弹头校验。
  - `FindBestTarget` / `InterceptionSuccess` Postfix 仅接管尚未被原生/IRBM17 结算的 `WorldObject`，不覆盖本地 `Thing` 逻辑。
- **空地协同防重复锁敌**：
  - 地面发射井 `Distributed` 模式只认 `CountActiveInterceptorsFor(target)`（统计在空 `isAntiAir` 弹、`activeLaunches`、`siloCovers.intendedTarget`）。
  - 天基拦截系统应在自定义 `WorldComponent` 中维护锁敌表（`missile.ID -> 在途天基拦截数`），并对 `CountActiveInterceptorsFor` 挂 Postfix 计入天基在途数，防止地面井对已被天基拦截的目标重复齐射。

### 4.3 推荐的天基预警与天基拦截 Harmony 切入点
| 目标方法 | 补丁类型 / 优先级 | 用途 | 风险与注意事项 |
| :--- | :--- | :--- | :--- |
| `IRBM.RadarUtility.IsMissileDetected(WorldObject_Missile, out int)` | Postfix / Normal | **天基预警统一入口**：若 `__result` 为 `false` 或 `level < 2`，按玩家在轨预警卫星/测控站覆盖覆写 `__result = true` 与 `level`（1/2）。 | 一次打通来袭警报、型号识别、世界/地图锁定框、发射井与 CIWS 锁敌。注意 `Alert_MissilePassingBy` 仍检查 `GetActiveRadars().Any(r => r.showPassingMissiles)` `[未找到/需实测：零地面雷达时过境警报需额外处理]`。 |
| `IRBM.WorldObject_Missile.PostAdd()` | Postfix / Normal | **全局发射事件捕获**：统一监听玩家、AI、巨石阵发射的全部导弹入世瞬间，用于助推段红外预警。 | 此时 `MissileComp.bodyDef`/`warheadDef` 与 `isAIFactionMissile` 均已就绪；需排除 `isAntiAir == true` 的友军拦截弹。 |
| `IRBM.Building_MissileSilo.CountActiveInterceptorsFor(WorldObject_Missile)` | Postfix / Normal | **空地防重复锁敌**：将金穹已指派给该导弹的天基拦截数累加到 `__result`。 | 仅影响 `AAMode.Distributed` 模式；`Saturated` 模式仍按间隔饱和齐射。 |
| `IRBM.WorldObject_Missile.OnArrived()` | Prefix / High(600) | **（仅作兜底）末端硬截杀**：若天基终端拦截成功，执行 `__instance.Destroy(); return false;`（参考 `IRBM17.UFShield`）。 | 不宜作主力拦截点；主力助推/中段拦截应放在自定义 `WorldComponent.WorldComponentTick()` 主动推进并调用 `Destroy()`，避免污染高频 `CompTick()`。 |

---

## 5. 1.7 无硬依赖反射范式

参考 `3860963583`（`IrbmRef.cs`/`Patcher.cs`）与 `IRBM17`（`SatelliteDefense.cs`）：不引用 `IRBM.dll`，通过遍历 `AppDomain.CurrentDomain.GetAssemblies()` 与 `AccessTools` 缓存句柄；热路径优先使用 `AccessTools.FieldRefAccess<object, T>` 零装箱读写，所有补丁按方法名动态查找并包裹 `try/catch` + `Log.WarningOnce`。

### 5.1 核心类型与成员访问权限速查（实测核对）
| 类型全名 | 成员名称与签名 | 访问权限 |
| :--- | :--- | :--- |
| `IRBM.WorldObject_Missile` | `MissileComp` (`WorldObjectComp_Missile`)、`TotalSphericalDistance` (`float`) | `public` 属性 |
| `IRBM.WorldObject_Missile` | `initialTile`, `destinationTile`, `targetCell`, `targetPawn`, `targetMapParent`, `targetVec`, `isAIFactionMissile`, `isAntiAir`, `targetMissile`, `targetSatellite` | `public` 实例字段 |
| `IRBM.WorldObject_Missile` | `GetPositionAt(float p)` / `OnArrived()` / `PostAdd()` | `public` 实例方法 |
| `IRBM.WorldObjectComp_Missile` | `bodyDef`, `warheadDef`, `currentSpeed`, `progress`, `distanceTraveled`, `currentStageIndex`, `assignedInterceptors`, `isAntiAirMode`, `currentPosition`, `currentVelocity` | `public` 实例字段 |
| `IRBM.WorldObjectComp_Missile` | `IsIncoming` (`bool`), `CurrentStage` (`MissileStage`) | `public` 属性 |
| `IRBM.WorldObjectComp_Missile` | `GetStealthMultiplier()` / `GetFuturePosition(float)` / `InitializeFlight(float, float)` | `public` 实例方法 |
| `IRBM.WorldObjectComp_Missile` | `TickAntiAirMissile()` / `totalArcLength` | `private` 方法 / 字段 |
| `IRBM.MissileBodyDef` | `size`, `minRange`, `maxRange`, `radarSignalSize`, `interceptionMultiplier`, `stages`, `aaStages`, `worldObjectDef` | `public` 实例字段 |
| `IRBM.MissileWarheadDef` | `category`, `payloadComps`, `drill`, `clusterCount`, `doomsdayAdvanceMinutes` | `public` 实例字段 |
| `IRBM.WorldObject_Satellite` | `orbitAxis`, `orbitAngle`, `observedTile` / `GetFuturePosition(float)` | `public` 字段 / 方法 |
| `IRBM.WorldObject_Satellite` | `orbitHeight`, `initialPosition`, `planarOffset` / `Tick()` | `private` 字段 / `protected` 方法 |
| `IRBM.RadarUtility` | `IsMissileDetected(WorldObject_Missile, out int)` / `CalculateIsMissileIncoming(WorldObject_Missile, Faction)` / `GetActiveRadars()` | `public static` 方法 |
| `IRBM.AIFactionMissileUtility` | `FindHostileSatellites(Faction)` / `IsSatelliteTargetable(WorldObject, WorldObject_Satellite)` / `UpdateAIAntiAir()` / `LaunchMissile(...)` | `public static` 方法 |
| `IRBM.Building_MissileSilo` | `loadedMissiles`, `activeLaunches`, `siloCovers`, `aaEnabled`, `aaMaxRange`, `aaMinProgress`, `aaMode`, `lastAAFireTick` | `public` 实例字段 |
| `IRBM.Building_MissileSilo` | `TickAutoAntiAir()` / `GetBestAATarget(bool)` / `CountActiveInterceptorsFor(WorldObject_Missile)` / `Launch(...)` / `RealLaunch(ActiveLaunch)` | `private` 实例方法 |
| `IRBM.Building_CIWS` | `Extension` (`CIWSExtension`) | `public` 属性 |
| `IRBM.Building_CIWS` | `currentTarget`, `forcedWorldTarget`, `interceptSkyfallers`, `IsTargetValid(ILoadReferenceable)`, `InterceptionSuccess(ILoadReferenceable)`, `GetAngleToWorldTarget(Vector3)` | `protected` 字段 / 方法 |
| `IRBM.Building_CIWS` | `FindBestTarget()` / `DoInterceptionCheck()` / `TryExecutePulseInterception()` | `private` 实例方法 |
| `IRBM.IRBM_TargetingUtility` | `ChoseAntiAirTarget(IIRBMLauncher, GlobalTargetInfo)` | `private static` 方法 |
| `IRBM17.Compatibility` | `Ciws`, `Silo` | `internal static` 字段 |
| `IRBM17.SatelliteDefenseSettings` | `Enabled`, `Target`, `Tube` | `internal` 实例字段 |
| `IRBM17.WorldObjectIndex` | `Satellites(List<WorldObject>)` / `Missiles(List<WorldObject>)` | `internal static` 方法 |

### 5.2 推荐无硬依赖反射与安全打补丁模板
```csharp
internal static class IrbmBridge
{
    public static readonly Type MissileType = FindType("IRBM.WorldObject_Missile");
    public static readonly Type MissileCompType = FindType("IRBM.WorldObjectComp_Missile");
    public static readonly Type SatelliteType = FindType("IRBM.WorldObject_Satellite");
    public static readonly Type RadarUtilityType = FindType("IRBM.RadarUtility");
    public static readonly Type SiloType = FindType("IRBM.Building_MissileSilo");
    public static readonly bool Irbm17Present = FindType("IRBM17.Compatibility") != null;
    public static bool Ready => MissileType != null && MissileCompType != null && SatelliteType != null;

    // 热路径零装箱字段句柄（1.7 CoreCLR + Harmony 2.x 已由 IRBM17 实测验证）
    public static readonly AccessTools.FieldRef<object, bool> IsAntiAir = SafeFieldRef<bool>(MissileType, "isAntiAir");
    public static readonly AccessTools.FieldRef<object, float> Progress = SafeFieldRef<float>(MissileCompType, "progress");
    public static readonly AccessTools.FieldRef<object, float> CurrentSpeed = SafeFieldRef<float>(MissileCompType, "currentSpeed");
    public static readonly PropertyInfo MissileCompProp = AccessTools.Property(MissileType, "MissileComp");
    public static readonly MethodInfo IsDetectedMethod = (RadarUtilityType == null || MissileType == null) ? null
        : AccessTools.Method(RadarUtilityType, "IsMissileDetected", new[] { MissileType, typeof(int).MakeByRefType() });

    public static Type FindType(string fullName)
    {
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            try { var t = asm.GetType(fullName, false); if (t != null) return t; } catch { }
        }
        return null;
    }

    private static AccessTools.FieldRef<object, T> SafeFieldRef<T>(Type type, string name)
    {
        var fi = type == null ? null : AccessTools.Field(type, name);
        return fi == null ? null : AccessTools.FieldRefAccess<object, T>(fi);
    }

    public static bool TryInvokeIsDetected(WorldObject missile, out int level)
    {
        level = 0;
        if (missile == null || IsDetectedMethod == null) return false;
        object[] args = { missile, 0 };
        bool hit = (bool)IsDetectedMethod.Invoke(null, args);
        level = (int)args[1]; // out 参数从 args 回读
        return hit;
    }

    public static void SafePatch(Harmony h, Type targetType, string method, Type[] args, MethodInfo pre = null, MethodInfo post = null, int priority = -1)
    {
        var mi = targetType == null ? null : AccessTools.Method(targetType, method, args);
        if (mi == null) { Log.Warning("[GoldenDome] Method missing: " + targetType?.FullName + "." + method); return; }
        var preH = pre == null ? null : new HarmonyMethod(pre) { priority = priority >= 0 ? priority : Priority.Normal };
        var postH = post == null ? null : new HarmonyMethod(post);
        h.Patch(mi, preH, postH);
    }
}
```

---

## 6. 1.7 XML Def 扩展约定

最小模板综合 `3854506822` 与 `3843324941`（LDR）的 1.7 实践；涉及 `IRBM.*` 类的 XML 节点需在 `About.xml` 中 `<loadAfter><li>kazepsi.irbm</li></loadAfter>`（若非必选依赖需加 `MayRequire="kazepsi.irbm"`）。

### 6.1 地面测控/天基指挥建筑（`ThingDef`）
- 建筑分类 `<designationCategory>IRBM</designationCategory>`（`uiOrder` 约定：发射井 `2000+`、雷达 `2100~2101`、近防炮 `2110+`）。
- 若需直接充当 IRBM 雷达节点，设 `<thingClass>IRBM.Building_AntiMissileRadar</thingClass>` 并附 `<li Class="IRBM.RadarExtension">`；若为独立测控站，使用自定义 `thingClass`/`CompProperties` + `CompPowerTrader` + `CompProperties_Flickable`。
```xml
<ThingDef ParentName="BuildingBase">
  <defName>GD_SpaceCommandStation</defName>
  <label>orbital tracking &amp; command center</label>
  <thingClass>GoldenDome.Building_SpaceCommand</thingClass> <!-- 或 IRBM.Building_AntiMissileRadar -->
  <tickerType>Normal</tickerType>
  <size>(5,5)</size>
  <designationCategory>IRBM</designationCategory>
  <uiOrder>2105</uiOrder>
  <comps>
    <li Class="CompProperties_Power">
      <compClass>CompPowerTrader</compClass>
      <basePowerConsumption>1200</basePowerConsumption>
    </li>
    <li Class="CompProperties_Flickable" />
    <li Class="GoldenDome.CompProperties_SpaceCommand">
      <maxLinkedSatellites>6</maxLinkedSatellites>
    </li>
  </comps>
  <researchPrerequisites><li>GD_GoldenDomeCore</li></researchPrerequisites>
</ThingDef>
```

### 6.2 研究节点（`ResearchProjectDef`）
- IRBM 科技页签为 `<tab>IRBM</tab>`，关键前置：`IRBM_OrbitalRecon`（`3,0`）、`IRBM_AdvancedInterception`（`5,4`）、`IRBM_OrbitalStrike`（`8,1`）。
- **坐标防重叠**：`IRBM` 页签 `X=0..9, Y=0..4` 中空闲参考格为 `(4,0)`、`(5,0)`、`(6,0)`、`(7,0)`、`(8,3)`、`(8,4)`；如节点较多可效仿 LDR 新建独立 `<ResearchTabDef>`。
```xml
<ResearchProjectDef>
  <defName>GD_GoldenDomeCore</defName>
  <label>space-based missile defense</label>
  <baseCost>3500</baseCost>
  <techLevel>Ultra</techLevel>
  <prerequisites>
    <li>IRBM_OrbitalRecon</li>
    <li>IRBM_AdvancedInterception</li>
  </prerequisites>
  <requiredResearchBuilding>HiTechResearchBench</requiredResearchBuilding>
  <requiredResearchFacilities><li>MultiAnalyzer</li></requiredResearchFacilities>
  <tab>IRBM</tab>
  <researchViewX>6</researchViewX>
  <researchViewY>0</researchViewY>
</ResearchProjectDef>
```

### 6.3 卫星 / 天基拦截器（`WorldObjectDef` + `IRBM.MissileWarheadDef` + Patch）
1. **在轨卫星 `WorldObjectDef`**：
```xml
<WorldObjectDef>
  <defName>GD_DefenseSatellite_Object</defName>
  <label>orbital defense satellite</label>
  <worldObjectClass>GoldenDome.WorldObject_DefenseSat</worldObjectClass>
  <selectable>true</selectable>
  <useDynamicDrawer>true</useDynamicDrawer>
  <expandingIcon>true</expandingIcon>
  <expandingIconTexture>UI/Icons/GD_DefenseSat</expandingIconTexture>
  <expandingIconPriority>115</expandingIconPriority>
  <texture>UI/Icons/GD_DefenseSat</texture>
  <drawAltitudeOffset>55</drawAltitudeOffset>
</WorldObjectDef>
```
2. **复用发射井入轨的卫星载荷（`IRBM.MissileWarheadDef`）**：
```xml
<IRBM.MissileWarheadDef>
  <defName>GD_Warhead_DefenseSat</defName>
  <label>orbital defense satellite</label>
  <category>Satellite</category>
  <techLevel>Ultra</techLevel>
  <aiCanUse>false</aiCanUse>
  <researchPrerequisites><li>GD_GoldenDomeCore</li></researchPrerequisites>
  <uiIconPath>UI/Icons/GD_DefenseSat</uiIconPath>
  <costList><Plasteel>120</Plasteel><ComponentSpacer>8</ComponentSpacer></costList>
  <payloadComps>
    <li Class="IRBM.WorldObjectCompProperties_SatellitePayload">
      <satelliteWorldObjectDef>GD_DefenseSatellite_Object</satelliteWorldObjectDef>
    </li>
  </payloadComps>
</IRBM.MissileWarheadDef>
```
3. **挂载到本体运载火箭（`Patches/`，参照 `1.7/Patches/SatelliteDefense.xml` 范式）**：
   - 本体可搭载卫星的火箭为 `IRBM_DF_5` 与 `IRBM_LGM_118`（及量子卫星专用的 `IRBM_Quantum_*`），通过 `PatchOperationAdd` 追加至 `compatibleWarheads`：
```xml
<Operation Class="PatchOperationAdd">
  <xpath>Defs/IRBM.MissileBodyDef[defName="IRBM_DF_5" or defName="IRBM_LGM_118"]/compatibleWarheads</xpath>
  <value><li>GD_Warhead_DefenseSat</li></value>
</Operation>
```
4. **新增反导/天基拦截弹体（`IRBM.MissileBodyDef` + `WorldObjectCompProperties_AntiAirPayload`）最小必填**：
   - 弹体：`<worldObjectDef>IRBM_Missile_Object</worldObjectDef>`、`<maxOverload>`、`<dragAcceleration>`、`<aaStages>`（至少 1 个 `Class="IRBM.AAStageStart"`，可选二段点火 `Class="IRBM.AAStageTerminal"`，均含 `<acceleration>` 与 `<durationTicks>`）、`<compatibleWarheads>`。
   - 弹头：`<category>AntiAir</category>` + `<li Class="IRBM.WorldObjectCompProperties_AntiAirPayload">`（`<interceptionEfficiency>`、`<visionRange>`、`<lockBreakAngle>`）。
