using OrderPilot.Application.Ports;

namespace OrderPilot.Api.Dashboard;

/// <summary>
/// 3D 指挥中心聚合接口。
/// 设计取舍:不复用 NL2SQL 管线 —— 这是固定口径的结构化报表查询,
/// 手写参数化 SQL 比让 LLM 每次现编更稳、更快、零成本。
/// NL2SQL 面向"开放问题",聚合接口面向"固定看板",两者不是重复而是分工。
/// </summary>
public static class DashboardEndpoint
{
    // 发货仓固定上海(模拟中国区中心仓)
    private const double WarehouseLng = 121.47;
    private const double WarehouseLat = 31.23;

    /// <summary>
    /// 客户城市经纬度(演示数据内置,真实场景应入客户主数据表)。
    /// </summary>
    private static readonly Dictionary<string, (double Lng, double Lat, string City)> CustomerCities = new()
    {
        ["华东机电设备有限公司"] = (121.47, 31.23, "上海"),
        ["苏州精工自动化科技"] = (120.62, 31.30, "苏州"),
        ["北方重工集团"] = (116.41, 39.90, "北京"),
        ["深圳鹏程电子"] = (114.06, 22.54, "深圳"),
        ["成都西部智能制造"] = (104.07, 30.57, "成都"),
        ["武汉长江电气"] = (114.31, 30.59, "武汉"),
    };

    public static async Task<IResult> GetDashboard(ISqlExecutor executor, CancellationToken ct)
    {
        var customerRows = await executor.ExecuteReadOnlyAsync(
            """
            SELECT c.id, c.name, c.level, ca.credit_limit - ca.credit_used - ca.frozen_amount AS available,
                   COALESCE(SUM(o.total_amount), 0) AS total_amount
            FROM customers c
            JOIN credit_accounts ca ON ca.customer_id = c.id
            LEFT JOIN orders o ON o.customer_id = c.id AND o.status NOT IN ('Cancelled', 'Rejected')
            GROUP BY c.id, c.name, c.level, available
            """,
            ct);

        var shipmentRows = await executor.ExecuteReadOnlyAsync(
            """
            SELECT s.tracking_no, s.carrier, s.status, o.order_no, c.name AS customer_name
            FROM shipments s
            JOIN orders o ON o.id = s.order_id
            JOIN customers c ON c.id = o.customer_id
            """,
            ct);

        var statsRows = await executor.ExecuteReadOnlyAsync(
            """
            SELECT
              (SELECT COUNT(*) FROM orders WHERE status NOT IN ('Cancelled', 'Rejected')),
              (SELECT COUNT(*) FROM shipments WHERE status = 'InTransit'),
              (SELECT COUNT(*) FROM shipments WHERE status = 'Exception')
            """,
            ct);

        var customers = customerRows.Rows.Select(r =>
        {
            var name = r[1]?.ToString() ?? string.Empty;
            var (lng, lat, cityName) = CustomerCities.GetValueOrDefault(name, (120.0, 30.0, "未知"));
            return new CustomerNode(
                name,
                r[2]?.ToString() ?? string.Empty,
                cityName,
                lng,
                lat,
                Convert.ToDouble(r[3]),
                Convert.ToDouble(r[4]));
        }).ToList();

        var shipments = shipmentRows.Rows.Select(r =>
        {
            var customerName = r[4]?.ToString() ?? string.Empty;
            var (toLng, toLat, _) = CustomerCities.GetValueOrDefault(customerName, (120.0, 30.0, "未知"));
            return new ShipmentArc(
                r[0]?.ToString() ?? string.Empty,
                r[1]?.ToString() ?? string.Empty,
                r[2]?.ToString() ?? string.Empty,
                r[3]?.ToString() ?? string.Empty,
                customerName,
                WarehouseLng,
                WarehouseLat,
                toLng,
                toLat);
        }).ToList();

        var statsRow = statsRows.Rows[0];
        var stats = new DashboardStats(
            Convert.ToInt32(statsRow[0]),
            Convert.ToInt32(statsRow[1]),
            Convert.ToInt32(statsRow[2]));

        return Results.Ok(new DashboardResponse(customers, shipments, stats));
    }
}
