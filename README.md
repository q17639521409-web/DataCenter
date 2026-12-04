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
--------------old-------------
好，我们正式开始搭建 **CrawlerSystem 爬虫管理系统**。

目前技术方案已经确定：

## **CrawlerSystem 技术方案**

前端

**Vue 3**

UI 框架

**Element Plus**

后端

**ASP.NET Core Web API**

运行环境

**.NET 10**

数据库

**PostgreSQL**

ORM

**EF Core + Npgsql**

前后端分离架构

这次我们不做一次性的简单爬虫，而是搭建一个后续可以不断扩展的项目。

第一版先实现：

1. ASP.NET Core Web API 项目搭建。
2. 项目分层和依赖关系。
3. PostgreSQL 数据库连接。
4. 爬虫任务管理接口。
5. HttpClient 网页请求。
6. AngleSharp HTML 解析。
7. 采集结果保存到 PostgreSQL。
8. Swagger 接口测试。

先不引入 Redis、消息队列、分布式爬虫等复杂组件，避免项目一开始就过度设计。

# **一、项目整体结构**

建议使用下面的 Solution 结构：

```
CrawlerSystem/
│
├── CrawlerSystem.sln
│
├── src/
│   ├── CrawlerSystem.Api/
│   │   ├── Controllers/
│   │   ├── Extensions/
│   │   ├── Middleware/
│   │   ├── Program.cs
│   │   └── appsettings.json
│   │
│   ├── CrawlerSystem.Core/
│   │   ├── Entities/
│   │   ├── DTOs/
│   │   ├── Enums/
│   │   └── Interfaces/
│   │
│   ├── CrawlerSystem.Infrastructure/
│   │   ├── Data/
│   │   ├── Configurations/
│   │   └── Repositories/
│   │
│   ├── CrawlerSystem.Engine/
│   │   ├── Http/
│   │   ├── Parsers/
│   │   ├── Models/
│   │   └── Services/
│   │
│   └── CrawlerSystem.Worker/
│       ├── Jobs/
│       └── Services/
│
└── tests/
    └── CrawlerSystem.Tests/
```

各层职责：

| 项目             | 职责                       |
| -------------- | ------------------------ |
| Api            | 接收 Vue 请求，提供 REST API    |
| Core           | 实体、DTO、接口、枚举             |
| Infrastructure | PostgreSQL、EF Core、数据库操作 |
| Engine         | HTTP 请求、HTML 解析、数据采集     |
| Worker         | 后台执行任务                   |
| Tests          | 单元测试和集成测试                |

## **项目引用关系**

**CrawlerSystem.Api**

**Engine**

**Infrastructure**

**Core**

**Core**

**CrawlerSystem.Worker**

引用 Engine、Infrastructure 和 Core

依赖原则：

- Core 不引用其他项目。
- Infrastructure 引用 Core。
- Engine 引用 Core。
- Api 引用 Core、Infrastructure、Engine。
- Worker 引用 Core、Infrastructure、Engine。

这样后续即使更换数据库或者爬虫引擎，也不会影响整个系统。

# **二、创建项目：完整命令**

以下命令以 Windows PowerShell 为例，Visual Studio 也可以直接打开生成的 `.sln` 文件。

## **1. 检查开发环境**

```
dotnet --version
dotnet --list-sdks
dotnet --list-runtimes
```

确保已经安装 .NET 10 SDK。

## **2. 创建解决方案和项目**

```
mkdir CrawlerSystem
cd CrawlerSystem

# 创建解决方案
dotnet new sln -n CrawlerSystem

# 创建 src 和 tests 目录
mkdir src
mkdir tests

# 创建 API 项目
dotnet new webapi -n CrawlerSystem.Api -o src/CrawlerSystem.Api -f net10.0 --use-controllers

# 创建类库项目
dotnet new classlib -n CrawlerSystem.Core -o src/CrawlerSystem.Core -f net10.0

dotnet new classlib -n CrawlerSystem.Infrastructure -o src/CrawlerSystem.Infrastructure -f net10.0

dotnet new classlib -n CrawlerSystem.Engine -o src/CrawlerSystem.Engine -f net10.0

# 创建 Worker 后台服务
dotnet new worker -n CrawlerSystem.Worker -o src/CrawlerSystem.Worker -f net10.0

# 创建测试项目
dotnet new xunit -n CrawlerSystem.Tests -o tests/CrawlerSystem.Tests -f net10.0
```

## **3. 添加项目到 Solution**

```
dotnet sln add src/CrawlerSystem.Api/CrawlerSystem.Api.csproj

dotnet sln add src/CrawlerSystem.Core/CrawlerSystem.Core.csproj

dotnet sln add src/CrawlerSystem.Infrastructure/CrawlerSystem.Infrastructure.csproj

dotnet sln add src/CrawlerSystem.Engine/CrawlerSystem.Engine.csproj

dotnet sln add src/CrawlerSystem.Worker/CrawlerSystem.Worker.csproj

dotnet sln add tests/CrawlerSystem.Tests/CrawlerSystem.Tests.csproj
```

## **4. 添加项目引用**

```
# Infrastructure 引用 Core
dotnet add src/CrawlerSystem.Infrastructure reference src/CrawlerSystem.Core

# Engine 引用 Core
dotnet add src/CrawlerSystem.Engine reference src/CrawlerSystem.Core

# Api 引用 Core
dotnet add src/CrawlerSystem.Api reference src/CrawlerSystem.Core

# Api 引用 Infrastructure
dotnet add src/CrawlerSystem.Api reference src/CrawlerSystem.Infrastructure

# Api 引用 Engine
dotnet add src/CrawlerSystem.Api reference src/CrawlerSystem.Engine

# Worker 引用 Core
dotnet add src/CrawlerSystem.Worker reference src/CrawlerSystem.Core

# Worker 引用 Infrastructure
dotnet add src/CrawlerSystem.Worker reference src/CrawlerSystem.Infrastructure

# Worker 引用 Engine
dotnet add src/CrawlerSystem.Worker reference src/CrawlerSystem.Engine

# Tests 引用 Core
dotnet add tests/CrawlerSystem.Tests reference src/CrawlerSystem.Core
```

# **三、安装 NuGet 包**

我们先安装第一版真正需要的包。

| NuGet 包                               | 安装项目           | 用途            |
| ------------------------------------- | -------------- | ------------- |
| Npgsql.EntityFrameworkCore.PostgreSQL | Infrastructure | PostgreSQL 驱动 |
| Microsoft.EntityFrameworkCore.Design  | Infrastructure | 数据库迁移         |
| AngleSharp                            | Engine         | HTML 解析       |
| Swashbuckle.AspNetCore                | Api            | Swagger UI    |
| Microsoft.EntityFrameworkCore.Tools   | Infrastructure | EF 工具支持       |

## **1. 安装 PostgreSQL 相关包**

```
dotnet add src/CrawlerSystem.Infrastructure package Npgsql.EntityFrameworkCore.PostgreSQL --version 10.0.4

dotnet add src/CrawlerSystem.Infrastructure package Microsoft.EntityFrameworkCore.Design --version 10.0.4
```

这里采用 EF Core 10 对应的 Npgsql 10.0.4 版本，避免 EF Core 主版本不一致。

[image](https://www.google.com/s2/favicons?domain=https://www.nuget.org\&sz=32)

Npgsql.EntityFrameworkCore.PostgreSQL 10.0.4+1



## **2. 安装 HTML 解析包**

```
dotnet add src/CrawlerSystem.Engine package AngleSharp
```

AngleSharp 支持 HTML DOM 解析和 CSS Selector，适合我们第一版爬虫引擎。

## **3. 安装 Swagger**

```
dotnet add src/CrawlerSystem.Api package Swashbuckle.AspNetCore
```

.NET 10 自带 OpenAPI 文档生成能力，但交互式 Swagger UI 需要另外添加 UI 组件。这里为了方便开发，直接使用 Swashbuckle。

[image](https://www.google.com/s2/favicons?domain=https://learn.microsoft.com\&sz=32)

Microsoft Learn+1



## **4. 安装 EF Core 命令行工具**

```
dotnet tool install --global dotnet-ef --version 10.0.4
```

如果之前已经安装：

```
dotnet tool update --global dotnet-ef --version 10.0.4
```

## **5. 恢复依赖**

```
dotnet restore
dotnet build
```

到这里，项目骨架就搭建好了。

# **四、第一版数据库设计**

第一版先建立两张核心表。

**1. crawler_task：爬虫任务表**

| 字段               | 类型           | 说明         |
| ---------------- | ------------ | ---------- |
| id               | uuid         | 主键         |
| task_name        | varchar(200) | 任务名称       |
| target_url       | text         | 目标网址       |
| title_selector   | varchar(500) | 标题 CSS 选择器 |
| content_selector | varchar(500) | 正文 CSS 选择器 |
| status           | varchar(30)  | 任务状态       |
| created_at       | timestamptz  | 创建时间       |
| last_run_at      | timestamptz  | 最后执行时间     |

**2. crawler_data：爬取结果表**

| 字段         | 类型          | 说明    |
| ---------- | ----------- | ----- |
| id         | uuid        | 主键    |
| task_id    | uuid        | 所属任务  |
| source_url | text        | 来源网址  |
| title      | text        | 标题    |
| content    | text        | 正文    |
| links_json | jsonb       | 提取的链接 |
| fetched_at | timestamptz | 采集时间  |

两张表的关系：

**crawler_task**

id (PK)

任务名称、目标 URL、解析规则

1 : N

**crawler_data**

id (PK) / task_id (FK)

标题、正文、链接、采集时间

# **五、编写第一版代码**

我们先实现最核心的业务闭环：

```
Vue
 ↓
POST /api/crawler-tasks
 ↓
创建爬虫任务
 ↓
POST /api/crawler-tasks/{id}/run
 ↓
HttpClient 请求网页
 ↓
AngleSharp 解析 HTML
 ↓
PostgreSQL 保存结果
 ↓
Vue 查询采集结果
```

## **1. Core：定义实体**

新建 `CrawlerSystem.Core/Entities/CrawlerTask.cs`

```
namespace CrawlerSystem.Core.Entities;

public class CrawlerTask
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string TaskName { get; set; } = string.Empty;

    public string TargetUrl { get; set; } = string.Empty;

    public string TitleSelector { get; set; } = "title";

    public string ContentSelector { get; set; } = "body";

    public string Status { get; set; } = "Pending";

    public DateTimeOffset CreatedAt { get; set; }
        = DateTimeOffset.UtcNow;

    public DateTimeOffset? LastRunAt { get; set; }
}
```

新建 `Entities/CrawlerData.cs`

```
namespace CrawlerSystem.Core.Entities;

public class CrawlerData
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid TaskId { get; set; }

    public string SourceUrl { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    public string LinksJson { get; set; } = "[]";

    public DateTimeOffset FetchedAt { get; set; }
        = DateTimeOffset.UtcNow;
}
```

这里暂时使用 string 存储任务状态，后续可以统一改为枚举。

## **2. Core：定义 DTO**

新建 `DTOs/CreateCrawlerTaskDto.cs`

```
namespace CrawlerSystem.Core.DTOs;

public class CreateCrawlerTaskDto
{
    public string TaskName { get; set; } = string.Empty;

    public string TargetUrl { get; set; } = string.Empty;

    public string TitleSelector { get; set; } = "title";

    public string ContentSelector { get; set; } = "body";
}
```

新建 `DTOs/CrawlerTaskDto.cs`

```
namespace CrawlerSystem.Core.DTOs;

public class CrawlerTaskDto
{
    public Guid Id { get; set; }

    public string TaskName { get; set; } = string.Empty;

    public string TargetUrl { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? LastRunAt { get; set; }
}
```

新建 `DTOs/CrawlerDataDto.cs`

```
namespace CrawlerSystem.Core.DTOs;

public class CrawlerDataDto
{
    public Guid Id { get; set; }

    public Guid TaskId { get; set; }

    public string SourceUrl { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    public string LinksJson { get; set; } = "[]";

    public DateTimeOffset FetchedAt { get; set; }
}
```

## **3. Core：定义爬虫引擎接口**

新建 `Interfaces/IPageCrawler.cs`

```
using CrawlerSystem.Core.Entities;

namespace CrawlerSystem.Core.Interfaces;

public interface IPageCrawler
{
    Task<CrawlerData> CrawlAsync(
        CrawlerTask task,
        CancellationToken cancellationToken = default);
}
```

新建 `Interfaces/ICrawlerTaskService.cs`

```
using CrawlerSystem.Core.DTOs;

namespace CrawlerSystem.Core.Interfaces;

public interface ICrawlerTaskService
{
    Task<List<CrawlerTaskDto>> GetTasksAsync();

    Task<CrawlerTaskDto?> GetTaskAsync(Guid id);

    Task<CrawlerTaskDto> CreateTaskAsync(
        CreateCrawlerTaskDto dto);

    Task<CrawlerDataDto> RunTaskAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<List<CrawlerDataDto>> GetDataAsync(Guid taskId);
}
```

这样做的好处是：API 不需要知道底层究竟使用什么 HTML 解析技术。

## **4. Infrastructure：数据库上下文**

新建 `Data/CrawlerDbContext.cs`

```
using CrawlerSystem.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace CrawlerSystem.Infrastructure.Data;

public class CrawlerDbContext : DbContext
{
    public CrawlerDbContext(
        DbContextOptions<CrawlerDbContext> options)
        : base(options)
    {
    }

    public DbSet<CrawlerTask> CrawlerTasks => Set<CrawlerTask>();

    public DbSet<CrawlerData> CrawlerData => Set<CrawlerData>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<CrawlerTask>(entity =>
        {
            entity.ToTable("crawler_task");

            entity.HasKey(x => x.Id);

            entity.Property(x => x.TaskName)
                .HasColumnName("task_name")
                .HasMaxLength(200)
                .IsRequired();

            entity.Property(x => x.TargetUrl)
                .HasColumnName("target_url")
                .IsRequired();

            entity.Property(x => x.TitleSelector)
                .HasColumnName("title_selector")
                .HasMaxLength(500);

            entity.Property(x => x.ContentSelector)
                .HasColumnName("content_selector")
                .HasMaxLength(500);

            entity.Property(x => x.Status)
                .HasColumnName("status")
                .HasMaxLength(30);

            entity.Property(x => x.CreatedAt)
                .HasColumnName("created_at");

            entity.Property(x => x.LastRunAt)
                .HasColumnName("last_run_at");
        });

        modelBuilder.Entity<CrawlerData>(entity =>
        {
            entity.ToTable("crawler_data");

            entity.HasKey(x => x.Id);

            entity.Property(x => x.TaskId)
                .HasColumnName("task_id");

            entity.Property(x => x.SourceUrl)
                .HasColumnName("source_url")
                .IsRequired();

            entity.Property(x => x.Title)
                .HasColumnName("title");

            entity.Property(x => x.Content)
                .HasColumnName("content");

            entity.Property(x => x.LinksJson)
                .HasColumnName("links_json")
                .HasColumnType("jsonb");

            entity.Property(x => x.FetchedAt)
                .HasColumnName("fetched_at");

            entity.HasOne<CrawlerTask>()
                .WithMany()
                .HasForeignKey(x => x.TaskId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(x => x.TaskId);
            entity.HasIndex(x => x.FetchedAt);
        });
    }
}
```

## **5. Engine：实现真正的爬虫引擎**

这是整个项目最核心的部分。

新建 `Parsers/HttpPageCrawler.cs`

```
using System.Text.Json;
using AngleSharp.Html.Parser;
using CrawlerSystem.Core.Entities;
using CrawlerSystem.Core.Interfaces;

namespace CrawlerSystem.Engine.Parsers;

public class HttpPageCrawler : IPageCrawler
{
    private readonly HttpClient _httpClient;

    public HttpPageCrawler(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<CrawlerData> CrawlAsync(
        CrawlerTask task,
        CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(
                task.TargetUrl,
                UriKind.Absolute,
                out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp
                && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("目标网址不合法");
        }

        // 请求网页
        using var response = await _httpClient.GetAsync(
            uri,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        response.EnsureSuccessStatusCode();

        // 获取 HTML
        var html = await response.Content.ReadAsStringAsync(
            cancellationToken);

        // 解析 HTML
        var parser = new HtmlParser();

        var document = await parser.ParseDocumentAsync(
            html,
            cancellationToken);

        // 提取标题
        var title = document
            .QuerySelector(task.TitleSelector)?
            .TextContent
            .Trim() ?? string.Empty;

        // 提取正文
        var content = document
            .QuerySelector(task.ContentSelector)?
            .TextContent
            .Trim() ?? string.Empty;

        // 提取所有链接
        var links = document
            .QuerySelectorAll("a[href]")
            .Select(x => x.GetAttribute("href"))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x =>
            {
                return Uri.TryCreate(
                    uri,
                    x,
                    out var linkUri)
                    ? linkUri.AbsoluteUri
                    : null;
            })
            .Where(x => x != null)
            .Distinct()
            .ToList();

        return new CrawlerData
        {
            TaskId = task.Id,
            SourceUrl = task.TargetUrl,
            Title = title,
            Content = content,
            LinksJson = JsonSerializer.Serialize(links),
            FetchedAt = DateTimeOffset.UtcNow
        };
    }
}
```

这段代码已经具备基础爬虫的核心能力：

- 自动请求网页。
- 获取 HTML。
- 根据 CSS Selector 提取标题。
- 根据 CSS Selector 提取正文。
- 提取网页中的所有超链接。
- 将采集结果封装为实体对象。

例如：

```
TitleSelector = "h1";
ContentSelector = ".article-content";
```

就可以根据不同网页的 HTML 结构配置不同的采集规则。

注意：这里的版本处理的是服务器返回的 HTML，不会执行网页 JavaScript。动态网页后续再接入 Playwright。

## **6. Infrastructure：实现任务服务**

新建 `Services/CrawlerTaskService.cs`

```
using CrawlerSystem.Core.DTOs;
using CrawlerSystem.Core.Entities;
using CrawlerSystem.Core.Interfaces;
using CrawlerSystem.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CrawlerSystem.Infrastructure.Services;

public class CrawlerTaskService : ICrawlerTaskService
{
    private readonly CrawlerDbContext _dbContext;
    private readonly IPageCrawler _pageCrawler;

    public CrawlerTaskService(
        CrawlerDbContext dbContext,
        IPageCrawler pageCrawler)
    {
        _dbContext = dbContext;
        _pageCrawler = pageCrawler;
    }

    public async Task<List<CrawlerTaskDto>> GetTasksAsync()
    {
        return await _dbContext.CrawlerTasks
            .AsNoTracking()
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new CrawlerTaskDto
            {
                Id = x.Id,
                TaskName = x.TaskName,
                TargetUrl = x.TargetUrl,
                Status = x.Status,
                CreatedAt = x.CreatedAt,
                LastRunAt = x.LastRunAt
            })
            .ToListAsync();
    }

    public async Task<CrawlerTaskDto?> GetTaskAsync(Guid id)
    {
        return await _dbContext.CrawlerTasks
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new CrawlerTaskDto
            {
                Id = x.Id,
                TaskName = x.TaskName,
                TargetUrl = x.TargetUrl,
                Status = x.Status,
                CreatedAt = x.CreatedAt,
                LastRunAt = x.LastRunAt
            })
            .FirstOrDefaultAsync();
    }

    public async Task<CrawlerTaskDto> CreateTaskAsync(
        CreateCrawlerTaskDto dto)
    {
        if (!Uri.TryCreate(
                dto.TargetUrl,
                UriKind.Absolute,
                out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp
                && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("目标网址必须是有效的 HTTP/HTTPS 地址");
        }

        if (string.IsNullOrWhiteSpace(dto.TaskName))
            throw new ArgumentException("任务名称不能为空");

        var task = new CrawlerTask
        {
            TaskName = dto.TaskName.Trim(),
            TargetUrl = uri.AbsoluteUri,
            TitleSelector = string.IsNullOrWhiteSpace(dto.TitleSelector)
                ? "title"
                : dto.TitleSelector,
            ContentSelector = string.IsNullOrWhiteSpace(dto.ContentSelector)
                ? "body"
                : dto.ContentSelector,
            Status = "Pending"
        };

        _dbContext.CrawlerTasks.Add(task);

        await _dbContext.SaveChangesAsync();

        return new CrawlerTaskDto
        {
            Id = task.Id,
            TaskName = task.TaskName,
            TargetUrl = task.TargetUrl,
            Status = task.Status,
            CreatedAt = task.CreatedAt,
            LastRunAt = task.LastRunAt
        };
    }

    public async Task<CrawlerDataDto> RunTaskAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var task = await _dbContext.CrawlerTasks
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (task == null)
            throw new KeyNotFoundException("爬虫任务不存在");

        if (task.Status == "Running")
            throw new InvalidOperationException("任务正在执行");

        task.Status = "Running";

        await _dbContext.SaveChangesAsync(cancellationToken);

        try
        {
            // 执行爬虫
            var data = await _pageCrawler.CrawlAsync(
                task,
                cancellationToken);

            // 保存采集结果
            _dbContext.CrawlerData.Add(data);

            task.Status = "Succeeded";
            task.LastRunAt = DateTimeOffset.UtcNow;

            await _dbContext.SaveChangesAsync(cancellationToken);

            return new CrawlerDataDto
            {
                Id = data.Id,
                TaskId = data.TaskId,
                SourceUrl = data.SourceUrl,
                Title = data.Title,
                Content = data.Content,
                LinksJson = data.LinksJson,
                FetchedAt = data.FetchedAt
            };
        }
        catch
        {
            task.Status = "Failed";
            task.LastRunAt = DateTimeOffset.UtcNow;

            await _dbContext.SaveChangesAsync(
                CancellationToken.None);

            throw;
        }
    }

    public async Task<List<CrawlerDataDto>> GetDataAsync(
        Guid taskId)
    {
        return await _dbContext.CrawlerData
            .AsNoTracking()
            .Where(x => x.TaskId == taskId)
            .OrderByDescending(x => x.FetchedAt)
            .Take(100)
            .Select(x => new CrawlerDataDto
            {
                Id = x.Id,
                TaskId = x.TaskId,
                SourceUrl = x.SourceUrl,
                Title = x.Title,
                Content = x.Content,
                LinksJson = x.LinksJson,
                FetchedAt = x.FetchedAt
            })
            .ToListAsync();
    }
}
```

这里我们已经实现了完整的任务执行过程。

需要说明：当前 `RunTaskAsync` 是同步等待采集完成的 MVP 实现，并发锁也只是简单状态判断。正式运行多任务时，要将执行放到 Worker 队列中，并使用数据库原子状态更新或分布式锁避免重复执行。

# **六、Api：实现 Web API 接口**

接下来让 Vue 可以调用后端。

## **1. 配置数据库连接**

修改 `CrawlerSystem.Api/appsettings.json`

```
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=crawler_system;Username=postgres;Password=你的数据库密码"
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*"
}
```

建议后续将数据库密码移到 User Secrets 或环境变量中，不要提交到 Git。

先在 PostgreSQL 创建数据库：

```
CREATE DATABASE crawler_system;
```

## **2. 注册依赖注入**

修改 `CrawlerSystem.Api/Program.cs`

```
using CrawlerSystem.Core.Interfaces;
using CrawlerSystem.Engine.Parsers;
using CrawlerSystem.Infrastructure.Data;
using CrawlerSystem.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Controller
builder.Services.AddControllers();

// Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// PostgreSQL
builder.Services.AddDbContext<CrawlerDbContext>(options =>
{
    var connectionString = builder.Configuration
        .GetConnectionString("DefaultConnection");

    options.UseNpgsql(connectionString);
});

// Crawler Service
builder.Services.AddScoped<
    ICrawlerTaskService,
    CrawlerTaskService>();

// HttpClient + Crawler Engine
builder.Services.AddHttpClient<
    IPageCrawler,
    HttpPageCrawler>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);

    client.DefaultRequestHeaders.UserAgent.ParseAdd(
        "CrawlerSystem/1.0");
});

// Vue 跨域配置
builder.Services.AddCors(options =>
{
    options.AddPolicy("VueCors", policy =>
    {
        policy
            .WithOrigins("http://localhost:5173")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var app = builder.Build();

// 开发环境启用 Swagger
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseCors("VueCors");

app.MapControllers();

app.Run();
```

这里使用 `AddHttpClient` 管理 HttpClient 生命周期，避免自己反复创建和销毁 HttpClient。

## **3. 创建爬虫任务 Controller**

新建 `Controllers/CrawlerTasksController.cs`

```
using CrawlerSystem.Core.DTOs;
using CrawlerSystem.Core.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace CrawlerSystem.Api.Controllers;

[ApiController]
[Route("api/crawler-tasks")]
public class CrawlerTasksController : ControllerBase
{
    private readonly ICrawlerTaskService _service;

    public CrawlerTasksController(
        ICrawlerTaskService service)
    {
        _service = service;
    }

    /// <summary>
    /// 获取任务列表
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetTasks()
    {
        var result = await _service.GetTasksAsync();

        return Ok(result);
    }

    /// <summary>
    /// 获取任务详情
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetTask(Guid id)
    {
        var result = await _service.GetTaskAsync(id);

        if (result == null)
            return NotFound("任务不存在");

        return Ok(result);
    }

    /// <summary>
    /// 创建爬虫任务
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateTask(
        [FromBody] CreateCrawlerTaskDto dto)
    {
        try
        {
            var result = await _service.CreateTaskAsync(dto);

            return CreatedAtAction(
                nameof(GetTask),
                new { id = result.Id },
                result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// 执行爬虫任务
    /// </summary>
    [HttpPost("{id:guid}/run")]
    public async Task<IActionResult> RunTask(
        Guid id,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.RunTaskAsync(
                id,
                cancellationToken);

            return Ok(result);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (HttpRequestException ex)
        {
            return StatusCode(502, new { message = ex.Message });
        }
        catch (TaskCanceledException)
        {
            return StatusCode(504, new
            {
                message = "网页采集超时或请求被取消"
            });
        }
    }

    /// <summary>
    /// 查询采集结果
    /// </summary>
    [HttpGet("{id:guid}/data")]
    public async Task<IActionResult> GetData(Guid id)
    {
        var result = await _service.GetDataAsync(id);

        return Ok(result);
    }
}
```

## **4. 目前已经实现的 API**

| 请求方式 | API 地址                         | 功能     |
| ---- | ------------------------------ | ------ |
| GET  | `/api/crawler-tasks`           | 查询任务列表 |
| GET  | `/api/crawler-tasks/{id}`      | 查询任务详情 |
| POST | `/api/crawler-tasks`           | 创建爬虫任务 |
| POST | `/api/crawler-tasks/{id}/run`  | 执行爬虫任务 |
| GET  | `/api/crawler-tasks/{id}/data` | 查询采集结果 |

这些接口就是后面 Vue 3 + Axios 要调用的接口。

# **七、创建数据库迁移**

现在代码已经有了数据库实体和 DbContext，需要生成 PostgreSQL 数据表。

在项目根目录执行：

```
dotnet ef migrations add InitialCreate `
    --project src/CrawlerSystem.Infrastructure `
    --startup-project src/CrawlerSystem.Api `
    --output-dir Data/Migrations
```

然后执行：

```
dotnet ef database update `
    --project src/CrawlerSystem.Infrastructure `
    --startup-project src/CrawlerSystem.Api
```

执行成功后，PostgreSQL 中应该能看到：

```
crawler_system
│
├── crawler_task
│
├── crawler_data
│
└── __EFMigrationsHistory
```

建议后续都通过 EF Core Migration 管理数据库结构，不要在代码运行时直接使用 `EnsureCreated()`。

# **八、启动项目并测试**

## **1. 编译**

```
dotnet build
```

## **2. 启动 API**

```
dotnet run --project src/CrawlerSystem.Api
```

启动后，打开终端输出的 Swagger 地址，一般类似：

```
https://localhost:7001/swagger
```

具体端口以你的 `launchSettings.json` 为准。

## **3. 测试创建任务**

Swagger 中找到：

`POST /api/crawler-tasks`

提交：

```
{
  "taskName": "示例网页采集",
  "targetUrl": "https://example.com",
  "titleSelector": "h1",
  "contentSelector": "body"
}
```

这里使用的是公开的示例网站，便于先验证整个请求和存储流程。

成功后会返回：

```
{
  "id": "生成的任务GUID",
  "taskName": "示例网页采集",
  "targetUrl": "https://example.com/",
  "status": "Pending",
  "createdAt": "2026-12-04T..."
}
```

## **4. 执行爬虫**

将返回的 GUID 填入：

```
POST /api/crawler-tasks/{id}/run
```

成功后返回类似：

```
{
  "id": "采集记录GUID",
  "taskId": "任务GUID",
  "sourceUrl": "https://example.com/",
  "title": "Example Domain",
  "content": "Example Domain...",
  "linksJson": "[\"https://www.iana.org/domains/example\"]",
  "fetchedAt": "2026-12-04T..."
}
```

## **5. 查询采集结果**

```
GET /api/crawler-tasks/{id}/data
```

如果能够查询到刚才保存的数据，就说明：

第一版核心流程已打通

- API 能正常运行。
- PostgreSQL 能正常连接。
- HttpClient 能正常请求网页。
- AngleSharp 能正常解析 HTML。
- EF Core 能正常保存采集数据。

# **九、与 Vue 3 + Element Plus 对接**

后端完成后，前端可以直接使用 Axios。

例如，你的 Vue 项目可以增加：

```
src/
├── api/
│   └── crawler/
│       └── task.js
│
├── views/
│   └── crawler/
│       ├── TaskList.vue
│       ├── TaskCreate.vue
│       └── CrawlerData.vue
│
└── router/
```

`src/api/crawler/task.js`

```
import request from '@/utils/request'

// 查询任务
export function getTaskList() {
  return request({
    url: '/api/crawler-tasks',
    method: 'get'
  })
}

// 创建任务
export function createTask(data) {
  return request({
    url: '/api/crawler-tasks',
    method: 'post',
    data
  })
}

// 执行任务
export function runTask(id) {
  return request({
    url: `/api/crawler-tasks/${id}/run`,
    method: 'post'
  })
}

// 查询采集结果
export function getCrawlerData(id) {
  return request({
    url: `/api/crawler-tasks/${id}/data`,
    method: 'get'
  })
}
```

这里假设你现有 Vue 项目已经封装了 Axios 请求工具 `@/utils/request`。

# **十、安全和后续改进**

当前代码是用于本地学习和验证的 MVP，还不能直接作为公网生产爬虫服务。

特别注意：

1. **SSRF 防护**：不能只检查 HTTP/HTTPS 协议。生产环境必须限制目标域名，阻止访问 localhost、内网 IP、云服务元数据地址，并防范 DNS 解析绕过。
2. **并发控制**：目前的任务状态判断不能保证多个请求同时执行时只运行一次。
3. **请求限制**：需要限制响应体大小、采集频率和单任务执行时间。
4. **异常管理**：需要统一记录 HTTP 错误、解析错误和数据库错误。
5. **后台执行**：当前 API 会等待采集完成，后续应该将任务放入 Worker 后台队列，由 Worker 执行。
6. **访问授权**：正式环境需要增加登录认证和权限控制。

# **十、第一阶段完成标准**

**开发进度检查**

0/10 已完成

完成 .NET 10 Solution 创建

所有项目引用关系配置正确

NuGet 包安装成功

PostgreSQL 连接成功

EF Core Migration 创建成功

Swagger 正常打开

创建爬虫任务成功

成功请求网页并解析 HTML

采集结果成功保存到 PostgreSQL

能够查询采集结果

**我的建议：先不要急着开发 Vue 页面。** 我们先确保后端这条链路完全跑通，再开始做前端任务管理。

接下来的第二阶段，我建议重点实现三个功能：

- 爬虫规则可视化配置：通过 Vue 页面配置 CSS Selector，不用修改 C# 代码。
- Worker 后台任务执行：API 接收任务后立即返回，Worker 负责实际采集。
- 多页面采集：从入口网页提取链接，再按照规则自动进入详情页采集。

这样最终做出来的就不是一个简单的网页抓取工具，而是一个真正的通用爬虫管理平台。

参考文档：

- [.NET 项目模板官方文档](https://learn.microsoft.com/zh-cn/dotnet/core/tools/dotnet-new-sdk-templates?utm_source=chatgpt.com)
- [Npgsql EF Core 官方文档](https://www.npgsql.org/efcore/?utm_source=chatgpt.com)
- [AngleSharp 文档](https://anglesharp.github.io/?utm_source=chatgpt.com)
- [ASP.NET Core OpenAPI 官方文档](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/openapi/aspnetcore-openapi?view=aspnetcore-10.0\&utm_source=chatgpt.com)