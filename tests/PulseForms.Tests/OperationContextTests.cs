using PulseForms.Infrastructure;
namespace PulseForms.Tests;

public sealed class OperationContextTests
{
    [Theory]
    [InlineData("valid-Request123")]
    [InlineData("0123456789abcdef")]
    public void Valid_ids_are_preserved(string id) => Assert.Equal(id, OperationContext.Normalize(id));
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("bad\r\nheader")]
    [InlineData("bad/value")]
    public void Unsafe_ids_are_replaced(string? id)
    {
        var result = OperationContext.Normalize(id); Assert.Equal(32, result.Length); Assert.True(Guid.TryParseExact(result, "N", out _));
    }
    [Fact]
    public async Task Nested_and_parallel_operations_do_not_leak_context()
    {
        Assert.Null(OperationContext.Current);
        using (OperationContext.Begin("parent"))
        {
            await Task.WhenAll(Enumerable.Range(0, 4).Select(async i =>
            {
                using var scope = OperationContext.Begin("child-" + i); await Task.Yield(); Assert.Equal("child-" + i, OperationContext.Current);
            }));
            Assert.Equal("parent", OperationContext.Current);
        }
        Assert.Null(OperationContext.Current);
    }
}
