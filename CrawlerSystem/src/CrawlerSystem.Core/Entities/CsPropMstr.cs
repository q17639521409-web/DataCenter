using SqlSugar;

namespace CrawlerSystem.Core.Entities;

/// <summary>
/// 饰品主表 + 当前最新价（每饰品每平台一行）
/// </summary>
[SugarTable("cs_prop_mstr")]
public class CsPropMstr
{
    /// <summary>市场哈希名（Steam 官方名），采集主键</summary>
    [SugarColumn(ColumnName = "cp_id", IsPrimaryKey = true, Length = 255)]
    public string CpId { get; set; } = string.Empty;

    /// <summary>道具名称</summary>
    [SugarColumn(ColumnName = "cp_name", Length = 255, IsNullable = true)]
    public string? CpName { get; set; }

    /// <summary>道具类型/分类</summary>
    [SugarColumn(ColumnName = "cp_type", Length = 255, IsNullable = true)]
    public string? CpType { get; set; }

    /// <summary>平台：buff / steam</summary>
    [SugarColumn(ColumnName = "cp_platform", IsPrimaryKey = true, Length = 32)]
    public string CpPlatform { get; set; } = string.Empty;

    /// <summary>在售最低价</summary>
    [SugarColumn(ColumnName = "cp_min_sale_price", DecimalDigits = 2, Length = 12, IsNullable = true)]
    public decimal? CpMinSalePrice { get; set; }

    /// <summary>在售数量</summary>
    [SugarColumn(ColumnName = "cp_sale_num", IsNullable = true)]
    public int? CpSaleNum { get; set; }

    /// <summary>求购最高价</summary>
    [SugarColumn(ColumnName = "cp_max_want_price", DecimalDigits = 2, Length = 12, IsNullable = true)]
    public decimal? CpMaxWantPrice { get; set; }

    /// <summary>求购数量</summary>
    [SugarColumn(ColumnName = "cp_want_num", IsNullable = true)]
    public int? CpWantNum { get; set; }

    /// <summary>采集时间（精确时间）</summary>
    [SugarColumn(ColumnName = "cp_collection_time", IsNullable = true)]
    public DateTime? CpCollectionTime { get; set; }

    /// <summary>是否参与每日采集</summary>
    [SugarColumn(ColumnName = "cp_is_active")]
    public bool CpIsActive { get; set; }

    /// <summary>租户号</summary>
    [SugarColumn(ColumnName = "TENANT_ID", Length = 32, IsNullable = true)]
    public string? TenantId { get; set; }

    /// <summary>乐观锁</summary>
    [SugarColumn(ColumnName = "REVISION", IsNullable = true)]
    public int? Revision { get; set; }

    /// <summary>创建人</summary>
    [SugarColumn(ColumnName = "CREATED_BY", Length = 32, IsNullable = true)]
    public string? CreatedBy { get; set; }

    /// <summary>创建时间</summary>
    [SugarColumn(ColumnName = "CREATED_TIME", IsNullable = true)]
    public DateTime? CreatedTime { get; set; }

    /// <summary>更新人</summary>
    [SugarColumn(ColumnName = "UPDATED_BY", Length = 32, IsNullable = true)]
    public string? UpdatedBy { get; set; }

    /// <summary>更新时间</summary>
    [SugarColumn(ColumnName = "UPDATED_TIME", IsNullable = true)]
    public DateTime? UpdatedTime { get; set; }
}
