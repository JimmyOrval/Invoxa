namespace Domain.Records;

public readonly record struct LineItemData
(
    string Description,
    decimal Quantity,
    decimal UnitPrice
);