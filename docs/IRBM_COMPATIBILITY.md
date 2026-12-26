# GD-X04 · 地球科技 2 与 IRBM 子模组适配调研

2026-12-25 · RimWorld 1.7 · 穹顶 V0.0.10 · 仅调研

> 本页记录 V0.0.10 时的调查。[V0.0.11](V0.0.11.md) 初版暂未开放冥王及两款专用近防弹药。[V0.0.19](V0.0.19.md) 已解除这项限制，并支持防空弹。

**优先建议**　先整理轨道库准入和筛选，再让预警星看见机群。最适合接入现有三档自动策略的新玩法是「保护我方机群」。玩家可在敌方拦截弹追击己方飞机时获得防护，不必让穹顶自动攻击整片空域。

## 核查范围

[地球科技稳定版作者说明](https://steamcommunity.com/workshop/filedetails/?id=3695591404&l=indonesian) 将 1.7 指向 [地球科技 2](https://steamcommunity.com/sharedfiles/filedetails/?id=3843324941)。本次未能直接读取新版工坊详情。以下依据本机启用配置、实际安装的 1.7 XML、子模组自带源码、程序集签名及本仓库代码。工坊链接用于识别项目。没有启动游戏，不能据此认定所有组合可用。

| 本机配置中的扩展 | 已有衔接 | 值得做的适配 |
| --- | --- | --- |
| [地球科技 2](https://steamcommunity.com/sharedfiles/filedetails/?id=3843324941) | 大量弹体仍用 IRBM 标准在途对象。机群本身和独立空中弹药走不同类型 | 机群预警、护航、手动对空，扩展运载火箭 |
| [末日天穹](https://steamcommunity.com/sharedfiles/filedetails/?id=3722200231) | 已有四款运载体补丁。两种钨星派生自 IRBM 卫星。战略轰炸机和水下平台另有类型 | 优先显示敌方轰炸机。保留潜航隐蔽，避免预警星无条件暴露水下平台 |
| [冥王](https://steamcommunity.com/sharedfiles/filedetails/?id=3748354722) | IRBM_HADES 与 IRBM_Warhead_HADES 走战略载荷，前置为量子纠缠投射 | 先测瓶装坍缩液能否从信标扣除、战略选点及命中归属。暂未发现必须另建发射器的依据 |
| [智能重新锁定](https://steamcommunity.com/sharedfiles/filedetails/?id=3847889761) 与 [兼容大修](https://steamcommunity.com/sharedfiles/filedetails/?id=3859576109) | 管理防空弹改锁、诱饵和机群投弹。大修提供可选的防区外投弹，实际开关未确认 | 护航只读取当前目标，改锁后释放旧占用。穹顶动能弹为独立类型，不能假定自动继承重锁机制 |
| [YQY 前置库](https://steamcommunity.com/sharedfiles/filedetails/?id=3818570810) | 其分类补丁作用于地面 Dialog_AssembleMissile | 穹顶独立装配窗口需自行提供筛选，不重复修改地面井界面 |

未启用的[联合防空](https://steamcommunity.com/sharedfiles/filedetails/?id=3840811748)本机 1.7 分支主要使用 FFF，不能直接照搬 1.6 的 IRBM 说明。[核武黎明](https://steamcommunity.com/sharedfiles/filedetails/?id=3819129227)及 [AT 立场](https://steamcommunity.com/sharedfiles/filedetails/?id=3716975621) 本机版本仅声明 1.6，暂缓。没有据此判断其他版本状态。

## 轨道库和运载体

《地球科技 2》1.7 Def 中排除抽象模板后有 176 个具名弹体、84 个具名弹头、22 个机型、53 个次级弹药定义。次级弹药不计入可装配导弹。84 个弹头中战术 60、战略 6、防空 17、卫星 1。以上包括条件定义。

按 [OrbitalMagazine.cs](../Source/GoldenDome/OrbitalMagazine.cs) 做静态近似，取本体和三个扩展的 Def，考虑启用条件、弹体一级父模板、非空研究项、飞行阶段、最大射程、IRBM 导弹类型、已有兼容列表及战术或战略载荷。假设相关研究均完成，得到地球科技 2 的 87 种候选弹体、末日天穹 8 种、冥王 1 种。没有执行游戏全部 XML 补丁、研究进度、动态 Def 修改或实际装配。例如末日天穹 Patches/adapter.xml 会追加兼容列表。数字仅作定位和复测索引。

- **容易混入的两项**　地球科技 2 的 Buildings_CIWS_LDR.xml 将 LDR_purse_laser_body 和 LDR_PZL60A_smartshell 用作交叉火力。两者尺寸 10，原始弹体无材料，匹配的战术载荷均只需 5 钢。现有筛选可能将频射激光和碎云炮弹列入轨道库。先实测，再按明确的专用弹体标记默认隐藏，允许玩家显示。避免按尺寸粗略封锁所有子模组。
- **适合提高可用性**　五款 LDR_AIR_Body 系列及无人机、小型火箭可能与战略弹体混排。建议支持搜索、来源、战术或战略、材料齐备筛选，标明弹体外壳材料。东风-61A 的定义用中程导弹弹体外壳，东风-41 用洲际外壳，不能按名称推断。
- **发射卫星**　[当前载体补丁](../1.7/Patches/DF61.xml) 仅覆盖本体四款及末日天穹四款。R-7、东风-41、民兵 III 可先测试。东风-51/51A、61A 等继承 ICBM_DF_Late_define，子节点没有独立 compatibleWarheads。直接加到现有 XPath 可能不命中，应在最终 Def 中逐型号去重校验，防止给整族弹体解锁。能在轨装配某款导弹，不代表地面井已能用它送卫星入轨。
- **已有联动**　地球科技 2 的 CH-802「彩虹」需末日天穹，UAV_Object 使用 WorldObject_Satellite，末日天穹的 Patch_UAV_LowOrbit 会调整轨道。先验证其在现有卫星列表及手动反卫星中的表现，避免重复登记。它不会自动获得穹顶预警星的全球探测权限。

## 预警和护航

1. **只读预警**　[WarningNetwork](../Source/GoldenDome/WarningNetwork.cs) 目前只列 IRBM 导弹、卫星及穹顶动能弹。建议在打开列表时增加 LDR_Air.WorldObject_AircraftSwarm 与 YQYIRBMpack.WorldObject_StrategicBomber，按敌我分栏，显示机型、剩余架数和定位。WorldObject_AirBattle 是战斗对象，不能当另一支机群计数。要保留原有侦察限制。
2. **护航**　[DomeScheduler](../Source/GoldenDome/DomeScheduler.cs) 在「保护我方设施」下，对防空弹只认 targetSatellite 的玩家归属。LDR_Air_IRBM.SwarmAntiAirRegistry.TryGetTarget 与 YQYIRBMpack.BomberAntiAirRegistry.TryGetTarget 提供额外目标查询。建议增加可选的「同时保护我方机群」。在现有扫描和开火复核时查当前目标，丢锁或转向诱饵后不再消耗护航额度。需验证大修接管后的真实目标来源。
3. **手动对空**　机群不是卫星。LDR 的 SwarmAntiAirFlight 命中时会用 TakeSwarmLoss(1) 扣一架，耗尽后再清理。建议先接入它的受击流程，禁止把一次成功直接等同于摧毁整个机群。独立 WorldObject_AirOrdnance 有自己的近防桥，应与已走 IRBM 的在途弹分开处理，避免重复结算。
4. **反击事件**　末日天穹的 Patch_MissilePostAdd_Retaliation 和 Patch_MissileOnArrived_Retaliation 会检查玩家发射的非防空弹。若作者设置、敌对关系、科技等条件满足，轨道发射也可能触发轰炸机反击。建议先观察一次现有事件，不额外生成第二支反击编队。

## 回归建议

- 仅本体时旧档可读，四种原载具仍可发射三种卫星，缺失可选模组不报错。
- 加地球科技 2，在完成研究的副本中比对地面井和轨道库。抽查两种特殊弹药、五个机群弹体和东风-61A 的继承。记录最终 Def 和材料总数。
- 加末日天穹与冥王，测试彩虹、钨星及冥王专用载荷，分别验证「地面送星」与「卫星发弹」。
- 开关重锁与大修，对照敌方机群、友方机群、自身防空弹、诱饵和机群投弹。观察是否重复占用、错误扣弹或把一个机群重复计数。所有战斗行为变更另行决定。
