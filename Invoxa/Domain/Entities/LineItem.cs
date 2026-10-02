namespace Domain.Entities;

public class LineItem
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public required Guid DocumentId { get; set; }
    public virtual Document? Document { get; init; }
    public string Description { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }

    internal LineItem(Guid documentId, string description, decimal quantity, decimal unitPrice)
    {
        DocumentId = documentId;
        Description = description;
        Quantity = quantity;
        UnitPrice = unitPrice;
    }
}