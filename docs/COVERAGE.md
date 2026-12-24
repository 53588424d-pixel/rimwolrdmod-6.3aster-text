# IRBM 1.7 覆盖计算

2026-12-24 核对本机 RimWorld 1.7.5041 和工坊 3854506822。这里的距离、信号和等级均为游戏内机制。

## V0.0.5 试验-33号的移动射程圈

同层卫星和目标使用实时 DrawPos，扣除 layer.Origin 后单位化。球冠占全球面积比例 f = (1 − cos θ) / 2。比较方向点积与 1 − 2f，含边界并预留 0.000001 浮点误差。发射后不再按移动中的射程圈撤销锁定。

| 模式 | f | 最小点积 | 球心角半径 | 表面弧长（近似世界格） |
| --- | ---: | ---: | ---: | ---: |
| 反导 | 35% | 0.30 | 72.54° | 1.2661 × R / A |
| 反卫星 | 60% | −0.20 | 101.54° | 1.7722 × R / A |

R 为层半径，A 为平均格长。比例分母是完整球体表面积，和新建存档时选了多少地表无关。反卫星范围跨越半球，正对发射星时环可能被星球遮住。旋转视角或看光标处的范围提示。判定使用有符号点积，不能取绝对值。瞄准时按与判定相同的阈值绘制 128 段小圆，关闭瞄准即停止绘制。详细实现见 [Shiyan33.cs](../Source/GoldenDome/Shiyan33.cs) 和 [OrbitMath.cs](../Source/GoldenDome/OrbitMath.cs)。

## V0.0.4 已启用的全域预警

只要当前世界有至少一颗仍在世界对象集合中、未销毁、归玩家所有的 GD_WarningSat_Object，就在 IRBM 查询非己方在途导弹时提供至少 2 级识别。无地面站、轨道高度、过顶或信号强度要求。额外卫星用于冗余。范围没有设置成一个很大的数字，也无需扫描星球上的地块。

世界对象按当前世界汇总，不另行过滤行星层。当前目标是主星球存档，跨层镜头切换未验证。卫星本体已绘制，目标菜单按世界对象计数，一群只列一条。

## IRBM 地面雷达如何算距离

核对 IRBM.dll 中 RadarUtility.IsMissileDetected 和 WorldObjectComp_Missile.GetStealthMultiplier。设 M 是导弹 DrawPos，B 是雷达所在 Map.Parent.DrawPos，A 是 Find.WorldGrid.AverageTileSize，D 是该雷达的 DetectionRange。

~~~text
有效距离（世界坐标单位） = D × A × s
探测命中 = |M − B| ≤ D × A × s
~~~

这是包含高度差的三维直线距离。没有弹体定义或组件时 s 为 1。对进入这条分支的非己方导弹，h = max(0, |M| − Find.WorldGrid.Surface.Radius)，s = clamp01((1 − 0.25 × exp(−0.02 × h)) × bodyDef.radarSignalSize)。例如设 D = 100、A = 1、信号系数 = 1、h = 0，阈值是 75 世界单位。多台有效雷达取命中者的最高等级，到 2 即可停止。不要把这个识别阈值直接当作拦截射程。

## 后续预警卫星区域模式建议

希望玩家看到的覆盖圈以星下点为中心时，按同一 PlanetLayer 上的地表弧长计算。卫星和导弹图标在移动，Tile 可能还在发射地。用两者各自的 DrawPos 减去 layer.Origin 再单位化，得到 u、v。拒绝层不同、位置无效、向量长度为零或半径和平均格长非正的输入。

~~~text
R = layer.Radius
A = layer.AverageTileSize
θ = acos(clamp(dot(u, v), −1, 1))
距离（近似世界格） = layer.ApproxDistanceInTiles(θ) = θ × R / A
覆盖圈角半径（度） = layer.TileRadiusToAngle(覆盖半径格数)
~~~

acos 的输入域为 [−1, 1]，输出为弧度，先限制浮点误差。[Microsoft Math.Acos 文档](https://learn.microsoft.com/en-us/dotnet/api/system.math.acos?view=net-10.0)。本机 Assembly-CSharp.dll 的 PlanetLayer.TileRadiusToAngle 返回度数，不可直接传给接受弧度的函数。这里算的是近似距离，未计算寻路费用。

只需判断是否覆盖时，对非负半径 L 可预先算 cos(min(π, L × A / R))。点积大于等于此阈值即在圈内。L ≥ πR/A 时直接全域，避免余弦周期导致超大半径反而缩小。若要画圈，圆心用卫星实时方向。先确认绘制接口要求的单位。多个覆盖圈取并集，不要求每颗星都覆盖目标。建议从 WarningNetwork.Apply 内的 Online 判断拆出目标覆盖查询，同时按同一规则过滤 Targets，避免菜单泄露圈外情报。

| 假设 R = 100，A = 1 | 夹角 | 地表距离（格） | 半径 160 格 |
| --- | ---: | ---: | --- |
| 同方向，不同高度 | 0° | 0 | 覆盖 |
| 相隔四分之一周 | 90° | 157.08 | 覆盖 |
| 星球对面 | 180° | 314.16 | 未覆盖 |

表中是假设值。具体半径和平均格长从当前层读取。离线测试 tools/VerifyHits/WarningChecks.cs 用两种格长调用游戏的两个换算方法，验证 0°、90°、180°。预警星仍保留全域模式。试验-33号的两个武器已启用各自的范围圈。
