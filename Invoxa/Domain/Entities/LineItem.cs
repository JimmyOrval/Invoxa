namespace Domain.Entities;

public class LineItem
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid DocumentId { get; init; }
    public Document? Document { get; init; }
    public string Description { get; private set; }
    public decimal Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }

    internal LineItem(Guid documentId, string description, decimal quantity, decimal unitPrice)
    {
        DocumentId = documentId;
        Description = description;
        Quantity = quantity;
        UnitPrice = unitPrice;
    }
}