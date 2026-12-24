# 边缘穹顶计划协作约定

依据项目提供的《AGENTS (1).md》整理。以任务和修改范围划分工作，工具可以替换。先读 [交接](HANDOFF.md) 和 [任务书](V0.1_TASK.md)，再打开 [接口备忘录](docs/IRBM_API_MEMO.md) 开头的实测勘误与对应章节。

## 工作边界

- 逻辑开发者（例如 DSH、6.3-Astar 或 Codex）负责玩法状态、存档契约、Harmony 补丁设计、逻辑与边界测试。没有本地环境时交付变更建议和待测项，不宣称实机通过。
- 本地验证者（例如 Antigravity）负责环境、工程、XML、打包和运行核验。只读游戏及工坊目录。检查未知签名后先把最小结论、版本、验证方式写入接口备忘录，再依此实现。避免上传反编译文件、游戏资源或未脱敏日志。
- 同一任务只设一个主编。开始前约定文件范围和依赖，跨范围改动先写明接口变化。只按当前任务推进，其他想法记录到 [提案](docs/EXTENSIONS.md)。
- 仓库根目录即 Mod 工程根。现有 About/About.xml、Source/GoldenDome/、1.7/{Assemblies,Defs,Patches,Languages,Textures}/。本地输出只放自有 DLL，发布包另建。简中与英文一起维护。 显示名使用「边缘穹顶计划」和「穹顶卫星打击群」。保持已发布的包 ID、程序集、类型名、Def 名和存档键不变。

## 工程约定

1. 游戏 1.7。声明 Harmony 和 `kazepsi.irbm` 必需依赖，loadAfter 含 `brrainz.harmony`、`Ludeon.RimWorld`、`kazepsi.irbm`。CIWS 解限可选。使用 `GD_`、命名空间 `GoldenDome`、Harmony ID `goldendome.irbm.patch`。世界地块使用 `PlanetTile`。
2. 工程目标 net10.0。IRBM.dll 仅作编译引用，设置 `Private=false`。不硬引用 IRBM17.dll 和其他子 Mod。私有或内部成员按准确签名反射，缓存访问器，异常只告警一次，禁用受影响功能并保留原版链。以本机 Harmony 3 签名为准。
3. 继承 IRBM.WorldObject_Satellite，重写 GetGizmos 和 GetInspectString。测控站优先继承 IRBM.Building_AntiMissileRadar，验证电力和过境开关。世界连线用三参重载或有效材质。
4. 统一由 WorldComponent 分批处理，初始间隔 10–15 游戏 Tick。禁用逐 Tick 全世界扫描及导弹 CompTick 补丁。分散模式通过 CountActiveInterceptorsFor 的 Postfix 增加有效在途数，并检查反向占用。成功只对仍有效且未销毁的导弹调用一次 Destroy，绝不触发 OnArrived。不得接管 IRBM17 或近防扩展已有的局部目标处理。
5. 每个持久字段写清存档键、默认值和迁移策略。WorldComponent、WorldObject、ThingComp 使用各自经核验的保存回调并调用基类。读档重建索引，清理失效引用。补丁签名、生命周期或版本存疑时先做最小实验。

## GitHub 同步

- 开始时执行 `git status -sb`、`git fetch origin`、`git log -3 --oneline --decorate`。有未提交改动先辨明归属，工作区干净才用 `git pull --ff-only`。多人同时开发使用 `feature/<任务号>-<主题>`，交接写清分支，合入 main 后才算主线完成。
- 每个可验证小步及暂停前更新任务勾选、HANDOFF 和对应测试记录。只暂存明确路径，运行 `git diff --cached --check` 并查看 `git diff --cached`。公共仓库不提交 .ref_src、bin、obj、.vs、第三方 DLL、存档、密钥或本机绝对路径。
- 提交信息带任务号。执行 `git push -u origin HEAD`，或通过已授权的 GitHub 连接器基于最新远端提交写入并快进同步。比较本地 HEAD 与远端同分支 SHA，再报告“已同步”。禁止强推。遇冲突先保留双方改动，未同步则记录本地 SHA 和原因。交接文档随变更一同提交，当前 SHA 从 Git 获取，避免文档自引用。
