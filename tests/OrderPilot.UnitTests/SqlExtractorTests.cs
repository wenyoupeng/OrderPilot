using FluentAssertions;
using OrderPilot.Agent.Pipeline;
using Xunit;

namespace OrderPilot.UnitTests;

public sealed class SqlExtractorTests
{
    [Fact]
    public void Extract_SqlCodeBlock_ReturnsSql()
    {
        var response = "```sql\nSELECT id FROM orders\n```";

        SqlExtractor.Extract(response).Should().Be("SELECT id FROM orders");
    }

    [Fact]
    public void Extract_SqlBlockWithSurroundingText_ExtractsOnlySql()
    {
        var response = "这是生成的查询:\n```sql\nSELECT id FROM orders\n```\n希望对你有帮助";

        SqlExtractor.Extract(response).Should().Be("SELECT id FROM orders");
    }

    [Fact]
    public void Extract_GenericCodeBlock_FallsBack()
    {
        var response = "```\nSELECT id FROM orders\n```";

        SqlExtractor.Extract(response).Should().Be("SELECT id FROM orders");
    }

    [Fact]
    public void Extract_BareSelect_FallsBack()
    {
        var response = "SELECT id FROM orders";

        SqlExtractor.Extract(response).Should().StartWith("SELECT");
    }

    [Fact]
    public void Extract_NoSql_ReturnsNull()
    {
        SqlExtractor.Extract("抱歉,我无法回答这个问题").Should().BeNull();
    }
}
