using FluentAssertions;
using OrderPilot.Agent.Validation;
using Xunit;

namespace OrderPilot.UnitTests;

/// <summary>
/// SqlValidator 是安全关键代码,要求全分支覆盖:
/// 每个拒绝路径都必须有对应的测试用例证明其生效。
/// </summary>
public sealed class SqlValidatorTests
{
    private static readonly string[] Tables = ["orders", "customers", "credit_accounts"];

    private readonly SqlValidator _validator = new(Tables);

    [Fact]
    public void Validate_NormalSelect_Passes()
    {
        var result = _validator.Validate("SELECT order_no, total_amount FROM orders");

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_JoinQuery_Passes()
    {
        var result = _validator.Validate(
            "SELECT o.order_no, c.name FROM orders o JOIN customers c ON c.id = o.customer_id");

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_WithCte_Passes()
    {
        var result = _validator.Validate(
            "WITH t AS (SELECT id FROM orders) SELECT * FROM orders");

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_TrailingSemicolon_Passes()
    {
        var result = _validator.Validate("SELECT id FROM orders;");

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_EmptySql_Rejected()
    {
        _validator.Validate(string.Empty).IsValid.Should().BeFalse();
        _validator.Validate("   ").IsValid.Should().BeFalse();
    }

    [Fact]
    public void Validate_InsertStatement_Rejected()
    {
        var result = _validator.Validate("INSERT INTO orders (id) VALUES (1)");

        result.IsValid.Should().BeFalse();
        result.RejectionReason.Should().Contain("SELECT");
    }

    [Fact]
    public void Validate_MultiStatementInjection_Rejected()
    {
        var result = _validator.Validate("SELECT id FROM orders; DROP TABLE orders");

        result.IsValid.Should().BeFalse();
        result.RejectionReason.Should().Contain("多条语句");
    }

    [Theory]
    [InlineData("SELECT id FROM orders WHERE name = 'x' UPDATE")]
    [InlineData("SELECT id FROM orders WHERE note LIKE '%DELETE%'")]
    [InlineData("DROP TABLE orders")]
    [InlineData("WITH x AS (SELECT 1) DELETE FROM orders")]
    public void Validate_DangerousKeywords_Rejected(string sql)
    {
        _validator.Validate(sql).IsValid.Should().BeFalse();
    }

    [Fact]
    public void Validate_SystemTable_Rejected()
    {
        var result = _validator.Validate("SELECT name FROM sqlite_master");

        result.IsValid.Should().BeFalse();
        result.RejectionReason.Should().Contain("白名单");
    }

    [Fact]
    public void Validate_NoTableReference_Rejected()
    {
        var result = _validator.Validate("SELECT 1 + 1");

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Validate_TableNameCaseInsensitive_Passes()
    {
        var result = _validator.Validate("SELECT id FROM ORDERS");

        result.IsValid.Should().BeTrue();
    }
}
