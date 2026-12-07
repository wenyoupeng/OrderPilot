using Microsoft.Data.Sqlite;

namespace OrderPilot.Infrastructure.Persistence;

/// <summary>
/// SQLite 数据库初始化器:建表 + 灌入模拟 DIOMIS 业务场景的测试数据。
/// 数据量级刻意控制在"足够演示各种查询模式"的规模:
/// 多客户多层级、信用正常/冻结/超额、订单全状态分布、物流含异常件。
/// </summary>
public static class OrderPilotDbInitializer
{
    public const string DefaultConnectionString = "Data Source=orderpilot.db";

    private const string SeedScript = """
        INSERT INTO customers (id, name, region, level, created_at) VALUES
        (1, '华东机电设备有限公司', '华东', 'A', '2023-01-15T08:00:00Z'),
        (2, '苏州精工自动化科技', '华东', 'B', '2023-03-22T08:00:00Z'),
        (3, '北方重工集团', '华北', 'A', '2022-11-05T08:00:00Z'),
        (4, '深圳鹏程电子', '华南', 'C', '2024-02-18T08:00:00Z'),
        (5, '成都西部智能制造', '西南', 'B', '2023-07-30T08:00:00Z'),
        (6, '武汉长江电气', '华中', 'B', '2024-05-12T08:00:00Z');

        INSERT INTO credit_accounts (customer_id, credit_limit, credit_used, frozen_amount, status, updated_at) VALUES
        (1, 500000.00, 320000.00, 0.00, 'Normal', '2024-11-20T10:00:00Z'),
        (2, 200000.00, 198000.00, 0.00, 'Normal', '2024-11-21T10:00:00Z'),
        (3, 1000000.00, 450000.00, 100000.00, 'Normal', '2024-11-22T10:00:00Z'),
        (4, 80000.00, 80000.00, 0.00, 'Frozen', '2024-11-15T10:00:00Z'),
        (5, 300000.00, 50000.00, 20000.00, 'Normal', '2024-11-23T10:00:00Z'),
        (6, 150000.00, 0.00, 0.00, 'Normal', '2024-11-24T10:00:00Z');

        INSERT INTO products (id, sku, name, category, list_price) VALUES
        (1, 'INV-6SE6440', 'MICROMASTER 440 变频器', '变频器', 4200.00),
        (2, 'PLC-S7-1200', 'SIMATIC S7-1200 PLC', 'PLC', 3600.00),
        (3, 'PLC-S7-1500', 'SIMATIC S7-1500 PLC', 'PLC', 9800.00),
        (4, 'HMI-TP1200', 'SIMATIC TP1200 精智面板', 'HMI', 5600.00),
        (5, 'SVC-V90', 'SINAMICS V90 伺服驱动器', '伺服', 3100.00),
        (6, 'BRK-5SY6', '5SY6 小型断路器', '低压电气', 85.00),
        (7, 'SEN-RFID', 'RF200 RFID 读写器', '传感器', 2200.00),
        (8, 'PWR-SITOP', 'SITOP 24V 电源模块', '电源', 680.00);

        INSERT INTO orders (id, order_no, customer_id, status, total_amount, created_at, approved_at) VALUES
        (1, 'SO-2024-0001', 1, 'Delivered', 126000.00, '2024-10-08T02:10:00Z', '2024-10-08T06:30:00Z'),
        (2, 'SO-2024-0002', 3, 'Delivered', 98000.00, '2024-10-15T07:45:00Z', '2024-10-15T09:00:00Z'),
        (3, 'SO-2024-0003', 2, 'Shipped', 36000.00, '2024-11-02T03:20:00Z', '2024-11-02T08:15:00Z'),
        (4, 'SO-2024-0004', 1, 'Approved', 16800.00, '2024-11-10T09:00:00Z', '2024-11-11T01:30:00Z'),
        (5, 'SO-2024-0005', 4, 'Rejected', 45000.00, '2024-11-12T06:40:00Z', NULL),
        (6, 'SO-2024-0006', 5, 'Delivered', 22400.00, '2024-11-14T02:00:00Z', '2024-11-14T05:00:00Z'),
        (7, 'SO-2024-0007', 3, 'Shipped', 294000.00, '2024-11-18T08:30:00Z', '2024-11-18T10:00:00Z'),
        (8, 'SO-2024-0008', 6, 'Created', 51000.00, '2024-11-25T01:15:00Z', NULL),
        (9, 'SO-2024-0009', 2, 'Cancelled', 12000.00, '2024-11-26T03:45:00Z', NULL),
        (10, 'SO-2024-0010', 1, 'Shipped', 84000.00, '2024-11-28T07:20:00Z', '2024-11-28T09:10:00Z');

        INSERT INTO order_lines (id, order_id, product_id, quantity, unit_price) VALUES
        (1, 1, 1, 30, 4200.00),
        (2, 2, 3, 10, 9800.00),
        (3, 3, 2, 10, 3600.00),
        (4, 4, 1, 4, 4200.00),
        (5, 5, 4, 5, 5600.00),
        (6, 5, 5, 5, 3400.00),
        (7, 6, 4, 4, 5600.00),
        (8, 7, 3, 30, 9800.00),
        (9, 8, 5, 15, 3400.00),
        (10, 9, 6, 100, 85.00),
        (11, 9, 8, 5, 700.00),
        (12, 10, 1, 20, 4200.00);

        INSERT INTO shipments (id, order_id, carrier, tracking_no, status, shipped_at, delivered_at) VALUES
        (1, 1, '顺丰速运', 'SF1234567890', 'Delivered', '2024-10-09T02:00:00Z', '2024-10-12T08:00:00Z'),
        (2, 2, '德邦物流', 'DB9876543210', 'Delivered', '2024-10-16T03:00:00Z', '2024-10-20T09:30:00Z'),
        (3, 3, '顺丰速运', 'SF2233445566', 'InTransit', '2024-11-03T02:30:00Z', NULL),
        (4, 6, '中通快运', 'ZT6677889900', 'Delivered', '2024-11-15T06:00:00Z', '2024-11-19T07:00:00Z'),
        (5, 7, '德邦物流', 'DB1122334455', 'Exception', '2024-11-19T04:00:00Z', NULL),
        (6, 10, '顺丰速运', 'SF5566778899', 'InTransit', '2024-11-29T02:00:00Z', NULL);

        INSERT INTO shipment_events (id, shipment_id, location, description, occurred_at) VALUES
        (1, 3, '上海青浦转运中心', '快件已发出', '2024-11-03T06:00:00Z'),
        (2, 3, '苏州分拨中心', '到达苏州分拨中心', '2024-11-04T01:00:00Z'),
        (3, 5, '北京大兴分拨中心', '快件已发出', '2024-11-19T08:00:00Z'),
        (4, 5, '天津中转场', '运输途中车辆故障,预计延误48小时', '2024-11-21T14:30:00Z'),
        (5, 6, '上海虹桥转运中心', '快件已发出', '2024-11-29T06:30:00Z'),
        (6, 6, '南京分拨中心', '到达南京分拨中心', '2024-11-30T03:00:00Z');
        """;

    private static readonly string[] SchemaStatements =
    [
        """
        CREATE TABLE customers (
            id INTEGER PRIMARY KEY,
            name TEXT NOT NULL,
            region TEXT NOT NULL,
            level TEXT NOT NULL,
            created_at TEXT NOT NULL
        )
        """,
        """
        CREATE TABLE credit_accounts (
            customer_id INTEGER PRIMARY KEY REFERENCES customers(id),
            credit_limit REAL NOT NULL,
            credit_used REAL NOT NULL,
            frozen_amount REAL NOT NULL,
            status TEXT NOT NULL,
            updated_at TEXT NOT NULL
        )
        """,
        """
        CREATE TABLE products (
            id INTEGER PRIMARY KEY,
            sku TEXT NOT NULL UNIQUE,
            name TEXT NOT NULL,
            category TEXT NOT NULL,
            list_price REAL NOT NULL
        )
        """,
        """
        CREATE TABLE orders (
            id INTEGER PRIMARY KEY,
            order_no TEXT NOT NULL UNIQUE,
            customer_id INTEGER NOT NULL REFERENCES customers(id),
            status TEXT NOT NULL,
            total_amount REAL NOT NULL,
            created_at TEXT NOT NULL,
            approved_at TEXT
        )
        """,
        """
        CREATE TABLE order_lines (
            id INTEGER PRIMARY KEY,
            order_id INTEGER NOT NULL REFERENCES orders(id),
            product_id INTEGER NOT NULL REFERENCES products(id),
            quantity INTEGER NOT NULL,
            unit_price REAL NOT NULL
        )
        """,
        """
        CREATE TABLE shipments (
            id INTEGER PRIMARY KEY,
            order_id INTEGER NOT NULL REFERENCES orders(id),
            carrier TEXT NOT NULL,
            tracking_no TEXT NOT NULL,
            status TEXT NOT NULL,
            shipped_at TEXT,
            delivered_at TEXT
        )
        """,
        """
        CREATE TABLE shipment_events (
            id INTEGER PRIMARY KEY,
            shipment_id INTEGER NOT NULL REFERENCES shipments(id),
            location TEXT NOT NULL,
            description TEXT NOT NULL,
            occurred_at TEXT NOT NULL
        )
        """,
    ];

    public static void Initialize(string connectionString)
    {
        using var connection = new SqliteConnection(connectionString);
        connection.Open();

        var existing = connection.CreateCommand();
        existing.CommandText = "SELECT count(*) FROM sqlite_master WHERE type='table' AND name='orders'";
        if ((long)(existing.ExecuteScalar() ?? 0L) > 0)
        {
            return;
        }

        foreach (var statement in SchemaStatements)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = statement;
            cmd.ExecuteNonQuery();
        }

        using var seed = connection.CreateCommand();
        seed.CommandText = SeedScript;
        seed.ExecuteNonQuery();
    }
}
