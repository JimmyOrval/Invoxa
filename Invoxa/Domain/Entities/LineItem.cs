namespace Domain.Entities;

public class LineItem
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid DocumentId { get; init; }
    public Document? Document { get; init; }
    public string Description { get; private set; }
    public decimal Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public int Position { get; private set; }

    internal LineItem(Guid documentId, int position, string description, decimal quantity, decimal unitPrice)
    {
        DocumentId = documentId;
        Position = position;
        Description = description;
        Quantity = quantity;
        UnitPrice = unitPrice;
    }
}