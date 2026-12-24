# 边缘穹顶计划 · Rim Dome Project

RimWorld 1.7 的 IRBM 扩展。完成「轨道打击」后研究「轨道拦截技术准备」，解锁两种单星载荷。继续研究「边缘穹顶计划」解锁六星打击群。三种载荷都支持四款本体载具和四款可选的《末日天穹》载具。

**[V0.0.7 激光、动能与共享弹药](docs/V0.0.7.md)**　选中穹顶卫星打击群，点击「武器」切换。待命可手动反导，反卫星在所有模式下均由玩家点选，覆盖全球面积 95%。在 Mod 设置的「边缘穹顶计划」内选择正义模式（默认，满编 6 发）或稍微平衡模式（满编 36 发，每 6 发独立补充 12 游戏小时）。试验-33号保持原有规则。

**[V0.0.6 穹顶自动拦截](docs/V0.0.6.md)**　选中打击群，先选保护范围，再把待命改成分散或饱和。每颗存活卫星提供一个独立通道。要保护盟友，选择「敌方导弹」并确保有探测覆盖。「非玩家导弹」也会拦截盟友的发射。

**[V0.0.5 试验-33号](docs/V0.0.5.md)**　选中玩家的试验-33号，选择「拦截导弹」或「拦截卫星」，在世界地图手动指定敌对目标。保留 [全域预警](docs/V0.0.4.md)。GitHub 源码不含 DLL，使用打包脚本生成安装包。

| 操作 | 方式 | 全球面积 | 独立冷却 |
| --- | --- | ---: | ---: |
| <img src="1.7/Textures/UI/Icons/GD_InterceptMissile.png" width="42" alt="拦截导弹"/> 拦截导弹 | 高速动能实体，接触必定摧毁 | 35% | 12 小时 |
| <img src="1.7/Textures/UI/Icons/GD_InterceptSatellite.png" width="42" alt="拦截卫星"/> 拦截卫星 | 即时判定一次，90% 成功 | 60% | 3 天 |

[覆盖计算](docs/COVERAGE.md) · [载具、研究](docs/V0.0.3.md)

| 试验-33号 | 预警卫星 | 穹顶卫星打击群 |
| --- | --- | --- |
| <img src="1.7/Textures/UI/Icons/GD_Shiyan33.png" width="84" alt="红色五星卫星"/> | <img src="1.7/Textures/UI/Icons/GD_WarningSat.png" width="84" alt="青色天线卫星"/> | <img src="1.7/Textures/UI/Icons/GD_CombatGroup.png" width="84" alt="金色六星环"/> |

| 你想做什么 | 从这里开始 |
| --- | --- |
| 接手当前进度 | [HANDOFF.md](HANDOFF.md) · [协作约定](AGENTS.md) |
| 查看里程碑和验收条件 | [V0.1 任务书](V0.1_TASK.md) · [测试矩阵](docs/TESTS.md) |
| 了解现实资料和玩法取舍 | [调研与设计](docs/DESIGN.md) |
| 对照本机版本、确认接口 | [IRBM 接口备忘录](docs/IRBM_API_MEMO.md) · [环境核对脚本](tools/Check-Baseline.ps1) |
| 提出类似的新系统 | [扩展提案模板与示例](docs/EXTENSIONS.md) |

本仓库只维护扩展项目。需要自行持有 RimWorld、Harmony 和 IRBM。本仓库不分发游戏或工坊程序集。
