# OrderPilot — 企业级 NL2SQL 订单管理智能体

用自然语言查询订单、物流、信用额度的企业级 AI Agent。C# / .NET 8 实现,业务场景模拟制造业订单管理系统(物流订单 + 客户信用管理两大核心模块)。

## 项目意义

市面上大多数 NL2SQL demo 止步于"把问题丢给 LLM,执行返回的 SQL"。这个项目要回答的是**企业场景下真正绕不开的工程问题**:

| 企业级问题 | 本项目的答案 |
|---|---|
| LLM 生成的 SQL 可信吗? | 不可信。**安全边界用确定性代码硬控制**(白名单校验器),不让模型自证安全 |
| 生成错了怎么办? | **self-correction 回路**:校验/执行失败携带错误反馈重新生成,有界重试(最多3次) |
| 大库表全塞进 prompt? | **Schema Linking** 先选表再生成,控制 token 成本与注意力稀释 |
| 怎么证明系统好用? | **测评集 + Execution Accuracy 指标**,可量化、可回归,不是"我感觉挺准" |
| 换模型/换数据库要重写吗? | **六边形架构**:LLM 与数据库都是端口,核心管线零依赖,可100%单测 |
| 出问题怎么排查? | 管线每个阶段产出 **trace step**,可观测性是一等公民 |

## 架构

```
┌─────────────────────────────────────────────────────────────┐
│  OrderPilot.Api        ASP.NET Core 接入层(REST + 前端页面)   │
├─────────────────────────────────────────────────────────────┤
│  OrderPilot.Agent      ★ 核心资产:NL2SQL 五阶段管线           │
│                                                              │
│   问题 ─→ ①SchemaLinking ─→ ②SQL生成(LLM) ─→ ③安全校验        │
│              ↑                            (确定性代码)        │
│              │                               │               │
│              │     ④只读执行(SQLite) ←────────┘               │
│              │        │                                      │
│              └────────┴── 失败反馈重试(≤3次)                   │
│                           │                                  │
│                     ⑤答案合成(LLM) ─→ 回答 + trace            │
├─────────────────────────────────────────────────────────────┤
│  OrderPilot.Application  端口(接口):ILlmClient/ISqlExecutor   │
│                          /ISchemaProvider —— 依赖倒置          │
├─────────────────────────────────────────────────────────────┤
│  OrderPilot.Infrastructure 适配器:SQLite / OpenAI兼容客户端   │
│                            / 离线Demo客户端                   │
├─────────────────────────────────────────────────────────────┤
│  OrderPilot.Domain       领域模型:订单/信用/物流实体+状态机    │
└─────────────────────────────────────────────────────────────┘
```

依赖方向严格向内:`Api → Agent/Application → Domain`,`Infrastructure` 实现端口接口。
**Agent 项目不引用 Infrastructure** —— 它根本不知道自己在跟哪家 LLM 说话。

## 关键设计细节

### 1. SQL 安全校验器(确定性,非LLM)

`OrderPilot.Agent/Validation/SqlValidator.cs`,多重防御:

- 单语句限制(防 `;DROP TABLE` 注入)
- 必须以 SELECT/WITH 开头(只读语义)
- 写操作关键字黑名单(INSERT/UPDATE/DELETE/DROP/PRAGMA/ATTACH…)
- 表白名单(禁查 sqlite_master 等系统表)
- 执行层二道保险:连接串 `Mode=ReadOnly` + 行数截断 + 5秒超时

**取舍说明**:字符串字面量中出现写关键字也会拒绝("宁误杀不放过")——金融级场景的保守选择。
为什么不用现成 SQL 解析器:ScriptDom 只支持 T-SQL 方言,对 SQLite 不适用,这是真实的工程权衡。

### 2. Self-Correction 回路

第一次生成的 SQL 未通过校验或执行报错时,把**具体错误原因**反馈给 LLM 重新生成:

```
问题 + 上一次SQL + 失败原因 → 重新生成
```

最多 3 次(**有界重试**,防止 token 烧钱死循环)。单元测试验证了反馈确实进入第二轮 prompt。

### 3. Schema Linking

v1 用中文业务关键词词典选表("物流"→shipments 系),零依赖、可解释、可单测;
核心表(orders/customers)始终兜底。升级路线是 embedding 向量召回——接口不变,实现可换。

### 4. LLM 接入

手写 HttpClient 调 **OpenAI 兼容协议**(`/v1/chat/completions`),不引厂商 SDK:
协议透明、零黑盒。任何兼容服务可接:本地 magpie 代理、vLLM、Ollama、DeepSeek、Azure OpenAI。

未配置时自动降级为**离线演示客户端**(规则匹配),保证零依赖跑通全链路——
它实现同一个 `ILlmClient` 端口,管线完全无感,这就是六边形架构的直接收益。

### 5. Prompt 工程要点

- DDL 内嵌**中文列注释**(`credit_limit REAL -- 信用额度上限`),准确率显著优于裸 DDL
- 方言约束(SQLite 与 MySQL/T-SQL 语法差异是常见踩坑点)
- 输出契约:"只输出SQL,```sql 包裹,禁止解释" + few-shot 示例锚定
- 提取器三级降级:```sql 块 → 任意代码块 → 裸 SELECT(模型不总守契约)

## 测评

`eval/nl2sql_evalset.json`:15 条测评用例,覆盖 easy/medium/hard 三档难度,
题型含单表查询、多表 JOIN、聚合、嵌套、时间过滤。

指标:**Execution Accuracy**(生成 SQL 的执行结果与金标 SQL 一致即正确,行级无序比较)。
不用 Exact Match——同一问题存在无数等价写法,字符串比对会大量误杀,Spider/BIRD 学术基准已公认此指标。

```bash
# 接真实模型跑测评
dotnet run --project tools/OrderPilot.Eval -- \
  --endpoint http://localhost:8000 --model your-model

# 离线模式(验证流程,分数不代表真实模型水平)
dotnet run --project tools/OrderPilot.Eval
```

## 快速开始

```bash
# 运行(需要 .NET 8 SDK)
dotnet run --project src/OrderPilot.Api
# 打开 http://localhost:5146 —— 内置对话页面

# 接入真实 LLM(magpie 代理或其他 OpenAI 兼容服务)
# 在 src/OrderPilot.Api/appsettings.json 或环境变量配置:
#   Llm__Endpoint=http://localhost:8000
#   Llm__Model=your-model-name

# 单元测试(28个)
dotnet test tests/OrderPilot.UnitTests
```

## Lint 与质量门禁

- **构建即检查**:`TreatWarningsAsErrors` + `EnforceCodeStyleInBuild`,任何 lint 违规 = 编译失败
- `.editorconfig`:命名规范(接口I前缀/方法PascalCase/异步方法Async后缀/私有字段_前缀)、
  文件作用域命名空间、var 使用约束等,安全类规则(CA1031/CA1054)强制为 error
- StyleCop.Analyzers + .NET 内置分析器(latest-recommended)
- 中文项目特调:关闭 SA1600(强制文档)/SA1629(句号结尾)等误报规则,取舍原因逐条注释在 `.editorconfig`

## 测试策略

- **SqlValidator 全分支覆盖** —— 安全关键代码,每个拒绝路径都有测试证明生效
- **管线编排测试用 Fake 端口**(不烧钱、确定性):重点验证 self-correction 反馈回路、有界重试、LLM 故障降级
- CI 含端到端冒烟测试(离线 Demo 模式跑通 HTTP 全链路)

## 路线图

- [ ] Embedding 版 Schema Linking(向量召回)
- [ ] 写入路径:下单/信用冻结工具调用 + 人工审批节点(HITL)
- [ ] 幂等与事务:订单创建防重复扣额度
- [ ] OpenTelemetry 追踪接入
- [ ] 测评集扩充至 100+ 条,接入 CI 回归
