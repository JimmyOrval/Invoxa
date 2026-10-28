using Application.Reconciliation;

namespace UnitTests.Application;

public class LinkBasisResolverTests
{
    [Theory]
    [InlineData(true, "PO-1", LinkBasis.Manual)]   // a human decision always shows as manual
    [InlineData(true, null, LinkBasis.Manual)]
    [InlineData(false, "PO-1", LinkBasis.Reference)]
    [InlineData(false, "  ", LinkBasis.Fallback)]  // a blank reference is no reference
    [InlineData(false, null, LinkBasis.Fallback)]
    public void The_basis_shows_how_strong_the_evidence_for_a_link_is(
        bool confirmedByHuman, string? reference, LinkBasis expected) =>
        Assert.Equal(expected, LinkBasisResolver.Resolve(confirmedByHuman, reference));
}