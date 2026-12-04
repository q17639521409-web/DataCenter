# DataCenter

CS2 饰品每日价格采集管理系统（Web API）。从 SteamDT 开放平台聚合 BUFF / Steam 等平台的饰品价格，存入数据库，提供 REST API 供前端查询与管理。

## 功能特性

- **饰品基础信息同步**：从 SteamDT 拉取全量饰品清单（marketHashName / 名称）
- **每日价格采集**：对勾选的饰品采集在售最低价、在售数量、求购最高价、求购数量
- **多平台聚合**：一次请求同时拿到 BUFF、Steam 等各平台价格（由 SteamDT 聚合）
- **价格历史**：每日快照存入历史表，可查询走势
- **采集任务管理**：异步执行、运行状态跟踪、日志记录、可取消
- **双数据库支持**：当前用 SQLite 临时运行，后期无缝切换 PostgreSQL，支持双写

## 技术栈

| 层 | 选型 |
|---|---|
| 框架 | .NET 9 ASP.NET Core Web API |
| ORM | SqlSugar（`SqlSugarCore`） |
| 数据库 | SQLite（当前）/ PostgreSQL（后期） |
| 数据源 | SteamDT 开放平台 API |
| 文档 | Swagger（Swashbuckle） |

> 注：项目文件当前目标框架为 `net9.0`。如需升级到 .NET 10，将各 `csproj` 的 `<TargetFramework>` 改为 `net10.0` 即可，无需改代码。

## 项目结构

```
CrawlerSystem/
├── CrawlerSystem.sln
├── src/
│   ├── CrawlerSystem.Api/            # REST API 入口、Swagger、CORS、装配
│   │   ├── Controllers/              # Items / Prices / SyncRuns 控制器
│   │   ├── Program.cs
│   │   └── appsettings.json          # 数据库 + SteamDT 配置
│   ├── CrawlerSystem.Core/           # 实体、DTO、接口、枚举、常量（无外部依赖）
│   │   ├── Constants/
│   │   ├── DTOs/
│   │   ├── Entities/
│   │   ├── Enums/
│   │   └── Interfaces/
│   ├── CrawlerSystem.Infrastructure/ # SqlSugar 双库实现、配置、DI 扩展
│   │   ├── Data/
│   │   └── Extensions/
│   ├── CrawlerSystem.Engine/         # HTTP 客户端、采集业务服务
│   │   ├── Http/                     # SteamDtClient（限流 + 重试）
│   │   ├── Models/
│   │   ├── Services/                 # ItemService / PriceSyncService
│   │   └── Extensions/
│   └── CrawlerSystem.Worker/         # 后台任务执行
│       ├── Jobs/                     # SyncWorker（BackgroundService）
│       ├── Services/                 # SyncQueue（内存 Channel 队列）
│       └── Extensions/
└── tests/
    └── CrawlerSystem.Tests/          # 单元测试（xUnit + Moq）
```

**依赖方向**：Api → Worker → Engine → Infrastructure → Core（Core 不依赖任何其他项目）。

## 数据库设计

### `cs_prop_mstr` — 饰品主表 + 当前最新价
每饰品每平台一行；`cp_platform = 'info'` 的行是饰品主记录（存名称/类型/启用标记，无价格），其他平台行存该平台最新价。

| 字段 | 类型 | 说明 |
|---|---|---|
| cp_id | varchar(255) | = marketHashName（Steam 官方名），主键之一 |
| cp_name | varchar(255) | 道具名称 |
| cp_type | varchar(255) | 道具类型/分类 |
| cp_platform | varchar(32) | 平台：info / buff / steam，主键之一 |
| cp_min_sale_price | numeric(12,2) | 在售最低价 |
| cp_sale_num | int | 在售数量 |
| cp_max_want_price | numeric(12,2) | 求购最高价 |
| cp_want_num | int | 求购数量 |
| cp_collection_time | timestamp | 采集时间 |
| cp_is_active | bool | 是否参与每日采集（仅 info 行有意义） |
| TENANT_ID / REVISION / CREATED_BY / CREATED_TIME / UPDATED_BY / UPDATED_TIME | | 审计字段 |

### `cs_prop_price_history` — 每日价格历史
`cp_collection_time` 规整为当天 00:00:00，保证每天一条，用于价格走势查询。

### `cs_sync_run` / `cs_sync_log` — 采集运行记录与日志

> 表结构由 SqlSugar CodeFirst 在启动时自动创建，无需手写建表 SQL。

## 快速开始

### 1. 申请 SteamDT API Key

前往 [SteamDT](https://www.steamdt.com) 注册 → 个人中心 → API 管理，申请免费 `API_KEY`。

### 2. 配置

编辑 `CrawlerSystem/src/CrawlerSystem.Api/appsettings.json`：

```json
{
  "Database": {
    "Primary": "Sqlite",
    "Connections": [
      { "Key": "Sqlite", "DbType": "Sqlite", "Enabled": true, "ConnectionString": "Data Source=datacenter.db" },
      { "Key": "PostgreSql", "DbType": "PostgreSQL", "Enabled": false, "ConnectionString": "Host=localhost;Port=5432;Database=datacenter;Username=postgres;Password=<你的密码>" }
    ]
  },
  "SteamDt": {
    "BaseUrl": "https://open.steamdt.com",
    "ApiKey": "<你的 API_KEY>",
    "RequestDelayMs": 1100
  }
}
```

> ⚠️ **安全提示**：不要把真实的 `ApiKey` 和数据库密码提交到代码仓库。建议用环境变量或 `appsettings.Development.json`（已被 `.gitignore` 忽略）覆盖。

### 3. 运行

```powershell
dotnet run --project CrawlerSystem/src/CrawlerSystem.Api --urls http://localhost:5080
```

启动后自动建表（SQLite 生成 `datacenter.db`）。打开 `http://localhost:5080/swagger` 调试接口。

## 接口一览

| 方法 | 路径 | 说明 |
|---|---|---|
| GET | `/api/items` | 饰品清单分页（可按 keyword / isActive 过滤） |
| POST | `/api/items/sync-base` | 从 SteamDT 同步全量饰品基础信息（异步，每天限 1 次） |
| POST | `/api/items` | 手动新增一个饰品（marketHashName） |
| PUT | `/api/items/{cpId}/active?active=true` | 启用/停用某饰品的每日采集 |
| DELETE | `/api/items/{cpId}` | 删除饰品（含价格历史） |
| GET | `/api/items/{cpId}/prices` | 某饰品各平台最新价 |
| GET | `/api/prices?cpId=&platform=&from=&to=` | 某饰品价格历史 |
| POST | `/api/prices/sync` | 触发全部启用饰品价格采集（异步） |
| POST | `/api/prices/sync/{cpId}` | 采集单个饰品价格（异步） |
| GET | `/api/sync-runs` | 采集运行记录分页 |
| GET | `/api/sync-runs/{id}/logs` | 某次运行的日志 |
| POST | `/api/sync-runs/{id}/cancel` | 取消某次运行中的任务 |

> `cpId` 即 marketHashName，含特殊字符时需 URL 编码。

## 典型使用流程

1. `POST /api/items/sync-base` — 拉取全量饰品清单（约几万条，写入 `cs_prop_mstr` 的 info 行，默认不启用）
2. 在前端/接口勾选要盯盘的饰品 → `PUT /api/items/{cpId}/active?active=true`
3. `POST /api/prices/sync` — 后台 Worker 串行采集所有启用饰品（每请求间隔 1.1s，遵守 SteamDT 60 次/分钟限流）
4. `GET /api/items/{cpId}/prices` 看最新价，`GET /api/prices` 看历史走势

## 切换到 PostgreSQL（后期）

**代码零改动**，只需改 `appsettings.json`：

- 填上 PG 连接串，把 `PostgreSql.Enabled` 改为 `true`
- 若想**双写**（SQLite + PG 同时存，迁移期保数据）：两个连接都 `Enabled=true`，读仍走主库
- 想**读切到 PG**：把 `Database.Primary` 改为 `PostgreSql`

写操作（增/改/删）会同时写入所有已启用的库，单库失败不影响其他库并记日志。

## 采集与限流

- SteamDT 限制：单个价格查询 60 次/分钟、基础信息 1 次/天
- 本系统请求间隔默认 1100ms（`SteamDt.RequestDelayMs`），单并发串行执行，留足余量
- 请求失败自动重试 2 次（1s、2s 指数退避），单饰品失败不中断整批任务

## 构建与测试

```powershell
# 构建
dotnet build CrawlerSystem/CrawlerSystem.sln

# 测试
dotnet test CrawlerSystem/CrawlerSystem.sln
```
