# 接手边缘穹顶计划

**交接点 V0.0.3 · 双星入轨与《末日天穹》兼容 · 2026-12-24**

主线 `main`。按 [V0.0.3 说明](docs/V0.0.3.md) 复现。保留原包 ID、打击群 Def 与存档键，新增 GD_OrbitalInterceptionPrep、两种载荷和两个独立世界对象 Def。两种单星共用 OrbitalSatellite，群组仍为 CombatGroup。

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
- V0.0.1 玩家反馈按键、扣血、退役正常，使用标准6搭载动能反导弹头能扣除成员。近防与受损读档仍待确认。V0.0.2 玩家反馈测试通过。V0.0.3 已完成打包和离线验证，游戏目录保留 V0.0.2。
- 轨道打击 → 轨道拦截技术准备（两种单星）→ 边缘穹顶计划（六星群）。三种载荷适配四款本体载具及《末日天穹》四种载具，不硬依赖该扩展。
- 12 月 24 日更新：已将计数器迁至正式项目，旧探针链接同一份源文件。`pwsh -NoProfile -File tools/Build-TestPackage.ps1` 已通过，产物在 `artifacts`，不要提交二进制。三条受击分支都已在离线进程安装并检查跳转，两个未来补丁的只读签名仅在离线工具中验证。未进入游戏，不能据此认定实际命中、通知或读档通过。

## 可以直接转交的任务

### 给 Antigravity 或本地工程执行者 · 实机验收 V0.0.3

> 先跑 T21，特别留意星舰的 5 号井管、研究前后菜单和旧档已完成穹顶但缺新前置时的结果。单星为原生耐久，确认不会触发打击群减员提示。再复核打击群旧档受损状态。

### 给 DSH 或逻辑开发者 · 后续双星计划

> GD-X02 的载荷、图标和入轨已交付。预警和拦截功能待后续开发。试验-33号只允许导弹和卫星目标，没有对地打击功能，冷却长于正常穹顶卫星打击群。先确定参数和 T20 验收。

## 每次暂停时更新本页

记录日期、任务号、工作分支、已改文件、验证命令与结果、未测项、已知风险、下一步和建议接手人。更新任务勾选与测试证据后按 [GitHub 同步流程](AGENTS.md#github-同步) 提交并核实远端。交接消息附分支和提交链接。无法推送就注明未同步及原因，不将本地成果标成远端已完成。
