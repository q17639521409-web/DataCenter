using SqlSugar;

namespace CrawlerSystem.Core.Entities;

/// <summary>
/// 每日价格历史快照（用于价格走势）
/// cp_collection_time 规整为当天 00:00:00，保证每天一条
/// </summary>
[SugarTable("cs_prop_price_history")]
public class CsPropPriceHistory
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true, ColumnDataType = "INTEGER")]
    public long Id { get; set; }

    /// <summary>市场哈希名</summary>
    [SugarColumn(ColumnName = "cp_id", Length = 255)]
    public string CpId { get; set; } = string.Empty;

    /// <summary>平台</summary>
    [SugarColumn(ColumnName = "cp_platform", Length = 32)]
    public string CpPlatform { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "cp_min_sale_price", DecimalDigits = 2, Length = 12, IsNullable = true)]
    public decimal? CpMinSalePrice { get; set; }

    [SugarColumn(ColumnName = "cp_sale_num", IsNullable = true)]
    public int? CpSaleNum { get; set; }

    [SugarColumn(ColumnName = "cp_max_want_price", DecimalDigits = 2, Length = 12, IsNullable = true)]
    public decimal? CpMaxWantPrice { get; set; }

    [SugarColumn(ColumnName = "cp_want_num", IsNullable = true)]
    public int? CpWantNum { get; set; }

    /// <summary>采集日期（规整为当天 00:00:00）</summary>
    [SugarColumn(ColumnName = "cp_collection_time")]
    public DateTime CpCollectionTime { get; set; }
}
