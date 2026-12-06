# 独立 BattleLab Harness

本目录是从主游戏工程提取的无头战斗运行器源码快照，可以整个复制到其他位置构建，不需要 Unity 编辑器、主工程 Assets/Tools 目录或预编译的 P10 DLL。

## 包含什么

| 目录 | 内容 |
| --- | --- |
| `Framework/` | 编译清单所需的 GameFramework、数据行定义与 Unity 替代层 |
| `Core/` | 战斗逻辑及必要的游戏接口替代层 |
| `Harness/Shared/` | 控制台入口、配置、布局与数据表加载、战斗运行 |
| `Harness/Level/` | LEVEL 同步决策协议及观测扩展 |
| `ThirdParty/` | 随源码保留的 GameFramework 许可证 |
| `source-map.json` | 提取时的原工程相对路径与源码 SHA-256；不是实验结果 |

源码来自当前可编译清单，保留源文件内容和许可证。`Source/Assets/...` 是本目录内的普通 C# 文件路径，不是对外部 Unity 工程的链接。该快照与 `Research/Level/Script/Harness` 分开维护；修改原工程后不会自动同步。更新快照时应重新核对编译清单、源码哈希和运行契约。

## 构建与启动检查

需要 .NET 10 SDK 和 PowerShell。项目没有 NuGet 包依赖，`NuGet.Config` 清空包源；机器仍须预装 .NET 10 对应 SDK/参考程序集。

在本目录执行：

```powershell
./build.ps1
./run.ps1 -Mode help
```

生成的运行文件位于 `artifacts/runtime/`。部署时复制整个目录，不要只拿 Harness.dll：还需 Core/Framework DLL、deps 和 runtimeconfig 文件。当前发布方式需要目标机器安装 .NET 10 Runtime；不是自包含运行时包。

也可以不使用 PowerShell 构建：

```text
dotnet publish Harness/P10Battle.Harness.csproj -c Release -o artifacts/runtime --configfile NuGet.Config
dotnet artifacts/runtime/P10Battle.Harness.dll --help
```

## 运行真实战斗前必须提供的输入

本次只提交代码与文档，不包含以下游戏运行输入：

1. 同版本游戏数据表快照：所需 `.bytes` 文件与有效 `manifest.json`。数据行结构必须与本目录的源码一致。
2. 导出的布局 JSON（位置、阵型等）。LEVEL 协议明确拒绝缺失布局后的回退。
3. 战斗配置 JSON：队伍、关卡、种子、模拟上限等；`layoutFile` 建议填写布局文件的绝对路径。

这些是运行输入，不是实验结果，但目前也没有放入 Git。可在本目录的 `input/` 下准备；该目录已忽略。不要把运行时指向原工程 `Assets/GameRes/DataTables`，Harness 会拒绝该路径。

```powershell
# 核验配置、加载数据与布局，不进入完整战斗循环；仍会产生本地检查输出。
./run.ps1 -Mode validate -DataTableDir ./input/tables -Config ./input/battle.json

# 输入核验后运行一局。
./run.ps1 -Mode battle -DataTableDir ./input/tables -Config ./input/battle.json
```

`run.ps1`显式把本目录作为`--repo-root`，为每次单局/校验生成不同的`out/BattleLab/run_<时间>_<标识>/`。输出文件不提交。

## Python/RL 接入

```powershell
./run.ps1 -Mode rl -DataTableDir ./input/tables
```

此模式输出hello并等待stdin中的协议请求，不会自动训练；客户端须按现有LEVEL协议发送reset/action/close等消息。也可直接启动进程：

```text
dotnet <runtime>/P10Battle.Harness.dll --rl-stdio --repo-root <独立根目录> --datatable-dir <快照绝对路径>
```

reset消息中的`outDir`必须落在`<独立根目录>/out/BattleLab/`内；布局仍需明确提供。PVP批处理入口为`--batch-stdin`，同样支持`--repo-root`与`--datatable-dir`。

机制宽版还会加载`mechanism_fields.json`、`mechanism_pending.json`及它们引用的证据。可通过`P10_MECHANISM_SCHEMA`、`P10_MECHANISM_PENDING`指定本地文件；未通过原准入校验的方案不能靠打包变成可训练版本。

本包只让C#战斗运行器独立。仓库现有Python训练脚本仍有主工程目录、冻结包和技能库依赖，未在此次改成独立训练发行包。

## 已完成验证与边界

- 本目录源码构建成功。
- 将源码复制到主工程之外的临时目录后，重新构建并执行`--help`验证启动；详见本次提交说明。
- 未重新运行完整战斗、训练或生成实验结果；没有据此宣称与历史模型/冻结运行时逐位一致。
- 构建时保留的`SYSLIB0051`警告来自GameFramework旧异常序列化构造函数，不影响本次编译。

`artifacts/`、`out/`、`input/`、`bin/`、`obj/`和日志均不纳入Git。第三方源码继续遵守其文件头与`ThirdParty/GameFramework/LICENSE.md`。
