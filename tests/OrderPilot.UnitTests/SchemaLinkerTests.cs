using FluentAssertions;
using OrderPilot.Agent.Linking;
using OrderPilot.Application.Ports;
using Xunit;

namespace OrderPilot.UnitTests;

public sealed class SchemaLinkerTests
{
    private sealed class FakeSchemaProvider : ISchemaProvider
    {
        private static readonly string[] Names =
            ["customers", "credit_accounts", "products", "orders", "order_lines", "shipments", "shipment_events"];

        public IReadOnlyList<TableSchema> GetTables() =>
            Names.Select(n => new TableSchema(n, n, [])).ToList();

        public string GetDdlScript() => string.Empty;
    }

    private readonly SchemaLinker _linker = new(new FakeSchemaProvider());

    [Fact]
    public void Link_LogisticsQuestion_SelectsShipmentTables()
    {
        var tables = _linker.Link("帮我查一下订单的物流轨迹");

        tables.Select(t => t.Name).Should().Contain(["shipments", "shipment_events"]);
    }

    [Fact]
    public void Link_CreditQuestion_SelectsCreditTables()
    {
        var tables = _linker.Link("各客户的信用额度还有多少");

        tables.Select(t => t.Name).Should().Contain("credit_accounts");
    }

    [Fact]
    public void Link_AlwaysIncludesCoreTables()
    {
        var tables = _linker.Link("随便问点什么");

        tables.Select(t => t.Name).Should().Contain(["orders", "customers"]);
    }

    [Fact]
    public void Link_ReturnsNoDuplicates()
    {
        var tables = _linker.Link("客户的订单物流情况");

        tables.Select(t => t.Name).Should().OnlyHaveUniqueItems();
    }
}
