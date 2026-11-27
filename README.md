# RJW 寄生虫 中文补全

给 **RimJobWorld - Parasite（淫欲寄生虫疾病）** 补上 XML 翻译层碰不到的那半句英文。

- `packageId`：`gnh.cn.cys.rjwparasite.zh`
- 版本：1.0.0
- 支持：RimWorld **1.6 / 1.7**
- 作者：大赢经直插白皮赢道
- 类型：Harmony 补丁（纯 C#，无 XML Def）

---

## 它解决什么

寄生虫的健康状态提示框里原本是：

```
感染来源：before it arrived (generated with it)（0秒前）
```

前半句是中文（走 Keyed），**冒号后面那截永远是英文** —— XML 怎么改都不变。

修好后：

```
感染来源：随它一同到来（随感染源生成）（0秒前）
```

---

## 根因（反编译取证）

反编译 `rjwparasite.HediffComp_InfectionSource.Describe()`：

```csharp
return "RJW_ParasiteCaughtFromAgo".Translate(source, 时间);
```

`source` 是**纯数据字符串**，由 `parasite_spreader` 各处**直接传进来，从未过 Translator**：

| 来源 | 传进来的字符串 |
|---|---|
| `spawn_with()` | `"before it arrived (generated with it)"` |
| `on_ingest()` | `"willingly letting it in"` |
| `TryAttackGroup()` | `"an attack by " + attacker.LabelShort` |
| `DescribeSource()` | route 以 `sex` 开头时 `"sex with " + source`，否则把 `"the environment (sex)"` 换成 `"filth during sex"` |

所以这是 **DLL 里的硬编码**，XML 翻译层碰不到。

---

## 修法

给 `Describe()` 挂 **Postfix**，改它的返回值：把结果里出现的英文来源短语逐个换成中文。

**为什么不在 `Describe` 之前拦 `source`：**

- `source` 有 7 个调用点，还会被外部模组通过 `ParasiteApi.Infect` 传进来
- 逐个改 `ldstr` 既漏又脆

**为什么用 Postfix 改 `__result` 而不是 Transpiler：**

- 只是字符串替换，不需要动 IL
- Transpiler 反而更容易被作者改实现打崩

**自动让路**：目标类型/方法都用 `AccessTools` 探测，找不到就记一条日志然后跳过；
方法签名变了也只是不再替换，**不会刷红字、不影响游戏**。

---

## 目录结构

```
RJW寄生虫-中文补全/
├── About/About.xml                      模组元数据
├── Assemblies/GNH_RjwParasite_Zh.dll    编译产物（游戏只从这里加载）
├── Source/
│   ├── GNH_RjwParasite_Zh.csproj        工程文件（2026-11-27 补建）
│   └── ParasiteZh.cs                    全部逻辑（160 行，含完整注释）
└── README.md                            本文件
```

---

## 编译

```bash
dotnet build Source/GNH_RjwParasite_Zh.csproj -c Release
```

产物直接落到 `Assemblies/GNH_RjwParasite_Zh.dll`。

### 依赖

**不需要**引用 `RimJobWorldparasite.dll` —— 源码里的目标全部用 `AccessTools` 按字符串探测。

编译只需要：

| 引用 | 来源 |
|---|---|
| `Assembly-CSharp.dll` | 游戏本体 |
| `0Harmony.dll` | Harmony 模组 |
| `UnityEngine*.dll` | 游戏本体 |

默认从 `..\..\modfix\GNH-LocalFixes\引用\` 取（本机维护的 1.6 引擎快照），
换机器用 `-p:RefsDir="..."` 覆盖。

### ⚠ 踩过的坑：`Compile Include` 的相对路径

本 `csproj` 与 `.cs` **同在 `Source\` 目录下**，所以 glob 必须是 `*.cs`。

2026-11-27 第一版写成 `Source\**\*.cs` → 相对路径变成 `Source\Source\**` → 一个文件都没匹配到。
**`dotnet build` 仍报「成功，0 警告 0 错误」，但产物是个 `typeCount=1 / methodCount=0` 的空程序集。**

靠 DecompilerServer 读出方法数才发现。**以后新建 csproj 必须核对产物里的方法数不为 0。**

---

## 验证记录

| 项 | 结果 |
|---|---|
| 编译 | 0 警告 0 错误 |
| DLL 版本串 | `1.0.0.0` = About `modVersion` 1.0.0 |
| 类型数（业务） | 2 个：`Bootstrap` + `SourceText` |
| 方法数（业务） | 5 个：`Bootstrap.cctor` + `SourceText.{Describe_Postfix, Translate, .cctor, FindNameEnd}` |
| 与旧产物对比 | 业务类型/方法**逐项签名一致**，无功能缺失 |

---

## 兼容性

| 游戏版本 | 状态 |
|---|---|
| **1.6** | ✅ 支持（net48 产物） |
| **1.7** | ✅ 支持（Waylith 引擎实测可加载 net48 产物） |
| Harmony | 必需，`loadAfter: brrainz.harmony` |
| RJW 寄生虫 | `loadAfter: rjwparasite`（缺失时自动让路，不报错） |

---

## 许可

本补丁为原创 Harmony 补丁，不含第三方模组的任何代码或资源。
