# 接手边缘穹顶计划

**交接点 V0.0.5 · M4-5 试验-33号手动拦截 · 2026-12-24**

主线 `main`。先看 [V0.0.5 说明与存档字段](docs/V0.0.5.md)。OrbitalSatellite.cs 和 Shiyan33.cs 管理手动命令与每星独立冷却。OrbitMath.cs 负责球冠、追击和接触。KineticInterceptor.cs 是新在途世界对象，InterceptorIndex.cs 跟踪占用并补充分散模式计数，WarningNetwork.cs 把它列入目标。原卫星 Def 和类型不变。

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
- V0.0.5 运行 `pwsh -NoProfile -File tools/Build-TestPackage.ps1` 通过。见 tools/VerifyHits/ShiyanChecks.cs、WarningChecks.cs 与 [测试记录](docs/TESTS.md)。artifacts 下有 ZIP 和 InstallTest-0.0.5，均不入库。未启动游戏或改动游戏和工坊目录，V0.0.4 尚未收到分项实机反馈。

## 可以直接转交的任务

### 给 Antigravity 或本地工程执行者 · 实机验收 V0.0.5

> 优先跑 T20、T23，使用旧档副本。确认按钮和射程圈分开，反卫星范围超过半球，旋转视角查看边界。测试拒绝无效目标、反导飞行中存读、目标提前消失、反卫星失败后冷却、两星独立计时。核对分散模式地面井，补跑 T22。

### 给 DSH 或逻辑开发者 · 衔接后续打击群

> 试验-33号仅手动，不加自动开火。先复盘实测，再开发打击群。不要把预警列表当成可攻击清单。沿用 [覆盖公式](docs/COVERAGE.md)，明确未来打击群的冷却、自动目标与分散占用规则，确认不重复计算动能弹。新拦截实体独立于 IRBM.WorldObject_Missile，其他扩展不一定把它识别为防空弹。

## 每次暂停时更新本页

记录日期、任务号、工作分支、已改文件、验证命令与结果、未测项、已知风险、下一步和建议接手人。更新任务勾选与测试证据后按 [GitHub 同步流程](AGENTS.md#github-同步) 提交并核实远端。交接消息附分支和提交链接。无法推送就注明未同步及原因，不将本地成果标成远端已完成。
