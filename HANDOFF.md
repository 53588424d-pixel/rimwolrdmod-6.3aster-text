# 接手金穹计划

**交接点 M1-1 → M1-2 · 2026-12-24**

主线 `main`，已完成资料、任务规划和 [最小编译工程](tools/CompatibilityProbe/CompatibilityProbe.csproj)。仅供编译核验，勿将探针放入游戏。没有可玩的构建，未修改游戏或工坊文件。提交以 `git log -1 --oneline --decorate` 为准。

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
- 已核查本体移动轨道、四类卫星、载荷表与子 Mod 继承关系。DF-61 是本体 IRBM_DF_61，DF-61A 是地球科技 2 的 IRBM_DF61A，后者继承载荷表。详见 [勘误](docs/IRBM_API_MEMO.md)。未验证游戏加载、合并后的载荷、发射、反卫星、存档或 TPS。[T01–18](docs/TESTS.md) 的实机部分均待执行。
- 最新方向为独立预警星与单实体打击／拦截卫星群，分开发射。暂定沿用本体轨道，每群共用冷却，允许地面雷达提供探测。固定防区和定点卫星留作提案。见 [玩法决策](docs/DESIGN.md)。
- 12 月 24 日增补：作战群多次受击才消失，范围大。暂拟 6 格、3 格以下含 3 格时新行动冷却翻倍、主星球覆盖。独立预警星按原规则。已跑 `pwsh -NoProfile -File tools/Test-GroupIntegrity.ps1` 并重编探针，计数逻辑和保存字段编译通过。尚未安装命中补丁。三条命中路径均存在提前发送击毁通知的风险，手动退役也走 Destroy。先看 [补核](docs/IRBM_API_MEMO.md) 和 T16–18。

## 可以直接转交的任务

### 给 Antigravity 或本地工程执行者 · M1-2

> 从 M1-2 接手。基于探针已验证的引用创建正式工程、About 与加载配置，验证游戏加载和只读补丁，先跑 T01–02。不要把探针作为发布 DLL。M2 先验证本体 DF-61 的卫星群与单独预警星，再测可选 DF-61A 的继承兼容。

### 给 DSH 或逻辑开发者 · 可与 M1 并行的设计核查

> 阅读备忘录第 4 节和勘误，核查 T07–10、T15–18 的状态变化。交付一张“事件、先决条件、状态变化、释放条件、读档结果”表，覆盖地面井先开盖、天基先占、两群一弹、同群打击与拦截争用、先被近防清除、失星和中途读档。明确哪些结论仍需本地验证，将待核实签名交回本地执行者。M1 未通过前不要绑定未经验证的 API。

## 每次暂停时更新本页

记录日期、任务号、工作分支、已改文件、验证命令与结果、未测项、已知风险、下一步和建议接手人。更新任务勾选与测试证据后按 [GitHub 同步流程](AGENTS.md#github-同步) 提交并核实远端。交接消息附分支和提交链接。无法推送就注明未同步及原因，不将本地成果标成远端已完成。
