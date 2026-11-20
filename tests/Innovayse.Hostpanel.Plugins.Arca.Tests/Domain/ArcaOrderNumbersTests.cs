using Innovayse.Hostpanel.Plugins.Arca.Domain;

namespace Innovayse.Hostpanel.Plugins.Arca.Tests.Domain;

/// <summary>Tests for the order number derived from a stored charge's idempotency key.</summary>
public class ArcaOrderNumbersTests
{
    /// <summary>The same key always gives the same number, which is what lets the gateway's order number act as the record of a charge.</summary>
    [Fact]
    public void FromIdempotencyKey_IsStablePerKey()
    {
        Assert.Equal(ArcaOrderNumbers.FromIdempotencyKey("key-1"), ArcaOrderNumbers.FromIdempotencyKey("key-1"));
    }

    /// <summary>Different keys give different numbers, each 25 lower case characters starting with the prefix letter.</summary>
    [Fact]
    public void FromIdempotencyKey_DiffersPerKeyAndHasAFixedShape()
    {
        var numbers = Enumerable.Range(0, 200).Select(i => ArcaOrderNumbers.FromIdempotencyKey($"key-{i}")).ToList();

        Assert.Equal(numbers.Count, numbers.Distinct().Count());
        Assert.All(numbers, n => Assert.Matches("^k[0-9a-f]{24}$", n));
    }

    /// <summary>A blank key is refused.</summary>
    [Fact]
    public void FromIdempotencyKey_WithBlankKey_Throws()
    {
        Assert.Throws<ArgumentException>(() => ArcaOrderNumbers.FromIdempotencyKey(" "));
    }
}
