using System.Globalization;
using Domain.Enums;

namespace Application.Explanation;

// Pure function: turns a finding and its documents into the facts the AI may phrase
// All differences are computed here; the model only words them
public static class DiscrepancyFactsBuilder
{
    public static DiscrepancyFacts Build(ExplanationInput input)
    {
        var (upstreamType, downstreamType) = Ends(input.Link);
        var upstream = input.Documents.FirstOrDefault(d => d.Type == upstreamType);
        var downstream = input.Documents.FirstOrDefault(d => d.Type == downstreamType);
        var computed = new List<ComputedFact>();

        switch (input.Type)
        {
            case DiscrepancyType.AmountMismatch when upstream is not null && downstream is not null:
            {
                AddAmountFacts(upstream, downstream, computed);
                break;
            }
            case DiscrepancyType.DateAnomaly
                when upstream?.IssueDate is { } upstreamDate && downstream?.IssueDate is { } downstreamDate:
            {
                var days = upstreamDate.DayNumber - downstreamDate.DayNumber;
                if (days > 0)
                    computed.Add(new ComputedFact("dated_before",
                        $"{downstream.Type} is dated {days.ToString(CultureInfo.InvariantCulture)} day(s) before {upstream.Type}"));
                break;
            }
            case DiscrepancyType.MissingLink:
            {
                computed.Add(new ComputedFact("upstream_document_found", "no"));
                break;
            }
            case DiscrepancyType.DuplicateReference:
            {
                var perType = string.Join(", ", input.Documents
                    .GroupBy(d => d.Type)
                    .OrderBy(g => g.Key.ToString(), StringComparer.Ordinal)
                    .Select(g => $"{g.Key}: {g.Count().ToString(CultureInfo.InvariantCulture)}"));
                computed.Add(new ComputedFact("documents_involved", perType));
                break;
            }
        }

        return new DiscrepancyFacts(input.Type, input.Link, input.Reference, input.Documents, computed);
    }

    private static void AddAmountFacts(
        ExplanationDocument upstream, ExplanationDocument downstream, List<ComputedFact> computed)
    {
        if (upstream.Currency != downstream.Currency)
        {
            computed.Add(new ComputedFact("currency_differs",
                $"{upstream.Type} is in {ExplanationFormat.CurrencyLabel(upstream.Currency)} " +
                $"but {downstream.Type} is in {ExplanationFormat.CurrencyLabel(downstream.Currency)}"));
            return; // no conversion: amounts in different currencies are not subtracted
        }

        if (!ExplanationFormat.IsComparable(upstream.Currency))
        {
            computed.Add(new ComputedFact("amounts_not_compared",
                "the currency is unspecified, so the amounts cannot be compared"));
            return;
        }

        if (upstream.TotalAmount is { } a && downstream.TotalAmount is { } b && a != b)
        {
            computed.Add(new ComputedFact("amount_difference",
                $"{ExplanationFormat.Amount(Math.Abs(a - b))} {ExplanationFormat.CurrencyLabel(upstream.Currency)}"));
            computed.Add(new ComputedFact("larger_amount_on", (a > b ? upstream : downstream).Type.ToString()));
        }
    }

    private static (DocumentType Upstream, DocumentType Downstream) Ends(LinkType link) => link switch
    {
        LinkType.PurchaseOrderToInvoice => (DocumentType.PurchaseOrder, DocumentType.Invoice),
        LinkType.InvoiceToPaymentVoucher => (DocumentType.Invoice, DocumentType.PaymentVoucher),
        LinkType.PaymentVoucherToBankStatement => (DocumentType.PaymentVoucher, DocumentType.BankStatement),
        _ => throw new ArgumentOutOfRangeException(nameof(link))
    };
}