namespace CrawlerSystem.Infrastructure.Data;

/// <summary>单个数据库连接配置</summary>
public class DbConnectionConfig
{
    public string Key { get; set; } = string.Empty;

    /// <summary>Sqlite / PostgreSQL</summary>
    public string DbType { get; set; } = "Sqlite";

    public bool Enabled { get; set; } = true;

    public string ConnectionString { get; set; } = string.Empty;
}

/// <summary>数据库总配置</summary>
public class DatabaseSettings
{
    /// <summary>读操作使用的主库 Key</summary>
    public string Primary { get; set; } = "Sqlite";

    public List<DbConnectionConfig> Connections { get; set; } = new();
}
