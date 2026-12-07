using OrderPilot.Application.Ports;

namespace OrderPilot.Infrastructure.Persistence;

/// <summary>
/// 静态 Schema 提供者。表结构元数据带中文业务注释 —— 这是 NL2SQL 准确率的关键杠杆:
/// LLM 看到 "credit_limit REAL -- 信用额度上限" 远比裸 DDL 生成得准。
/// 真实企业场景下此处可改为从数据字典/元数据中心读取。
/// </summary>
public sealed class StaticSchemaProvider : ISchemaProvider
{
    private static readonly IReadOnlyList<TableSchema> Tables =
    [
        new TableSchema("customers", "客户主表", [
            new ColumnSchema("id", "INTEGER", "客户ID", false),
            new ColumnSchema("name", "TEXT", "客户名称", false),
            new ColumnSchema("region", "TEXT", "大区:华东/华北/华南/西南/华中", false),
            new ColumnSchema("level", "TEXT", "客户等级:A/B/C", false),
            new ColumnSchema("created_at", "TEXT", "建档时间(ISO8601)", false),
        ]),
        new TableSchema("credit_accounts", "客户信用账户表(一客户一行)", [
            new ColumnSchema("customer_id", "INTEGER", "客户ID,关联customers.id", false),
            new ColumnSchema("credit_limit", "REAL", "信用额度上限(元)", false),
            new ColumnSchema("credit_used", "REAL", "已用信用额度(元)", false),
            new ColumnSchema("frozen_amount", "REAL", "冻结金额(元)", false),
            new ColumnSchema("status", "TEXT", "账户状态:Normal/Frozen/Closed", false),
            new ColumnSchema("updated_at", "TEXT", "最近变动时间", false),
        ]),
        new TableSchema("products", "产品主数据表", [
            new ColumnSchema("id", "INTEGER", "产品ID", false),
            new ColumnSchema("sku", "TEXT", "产品型号编码", false),
            new ColumnSchema("name", "TEXT", "产品名称", false),
            new ColumnSchema("category", "TEXT", "品类:变频器/PLC/HMI/伺服/低压电气/传感器/电源", false),
            new ColumnSchema("list_price", "REAL", "标准单价(元)", false),
        ]),
        new TableSchema("orders", "销售订单主表", [
            new ColumnSchema("id", "INTEGER", "订单ID", false),
            new ColumnSchema("order_no", "TEXT", "订单编号,形如SO-2024-0001", false),
            new ColumnSchema("customer_id", "INTEGER", "客户ID,关联customers.id", false),
            new ColumnSchema("status", "TEXT", "状态:Created/Approved/Shipped/Delivered/Rejected/Cancelled", false),
            new ColumnSchema("total_amount", "REAL", "订单总金额(元)", false),
            new ColumnSchema("created_at", "TEXT", "下单时间", false),
            new ColumnSchema("approved_at", "TEXT", "审核时间,未审核为NULL", true),
        ]),
        new TableSchema("order_lines", "订单行明细表", [
            new ColumnSchema("id", "INTEGER", "行ID", false),
            new ColumnSchema("order_id", "INTEGER", "订单ID,关联orders.id", false),
            new ColumnSchema("product_id", "INTEGER", "产品ID,关联products.id", false),
            new ColumnSchema("quantity", "INTEGER", "数量", false),
            new ColumnSchema("unit_price", "REAL", "成交单价(元)", false),
        ]),
        new TableSchema("shipments", "物流发货单表(一个订单可多次发货)", [
            new ColumnSchema("id", "INTEGER", "发货单ID", false),
            new ColumnSchema("order_id", "INTEGER", "订单ID,关联orders.id", false),
            new ColumnSchema("carrier", "TEXT", "承运商,如顺丰速运/德邦物流", false),
            new ColumnSchema("tracking_no", "TEXT", "运单号", false),
            new ColumnSchema("status", "TEXT", "状态:Pending/InTransit/Exception/Delivered", false),
            new ColumnSchema("shipped_at", "TEXT", "发货时间", true),
            new ColumnSchema("delivered_at", "TEXT", "签收时间,未签收为NULL", true),
        ]),
        new TableSchema("shipment_events", "物流轨迹事件表", [
            new ColumnSchema("id", "INTEGER", "事件ID", false),
            new ColumnSchema("shipment_id", "INTEGER", "发货单ID,关联shipments.id", false),
            new ColumnSchema("location", "TEXT", "事件发生地点", false),
            new ColumnSchema("description", "TEXT", "事件描述", false),
            new ColumnSchema("occurred_at", "TEXT", "事件发生时间", false),
        ]),
    ];

    public IReadOnlyList<TableSchema> GetTables() => Tables;

    public string GetDdlScript()
    {
        var lines = new List<string>();
        foreach (var table in Tables)
        {
            lines.Add($"-- {table.Description}");
            lines.Add($"CREATE TABLE {table.Name} (");
            lines.Add(string.Join(",\n", table.Columns.Select(c =>
                $"  {c.Name} {c.DataType}{(c.IsNullable ? string.Empty : " NOT NULL")} -- {c.Description}")));
            lines.Add(");");
            lines.Add(string.Empty);
        }

        return string.Join("\n", lines);
    }
}
