namespace Infrastructure.Ai;

internal static class ExtractionSchema
{
    private static Dictionary<string, object> Prop(string type, bool nullable = false)
    {
        var p = new Dictionary<string, object> { ["type"] = type };
        if (nullable) p["nullable"] = true;
        return p;
    }

    private static Dictionary<string, object> Field(string valueType) => new()
    {
        ["type"] = "OBJECT",
        ["properties"] = new Dictionary<string, object>
        {
            ["value"] = Prop(valueType, nullable: true),
            ["confidence"] = Prop("NUMBER"),
            ["source"] = StringEnum("PRINTED", "HANDWRITTEN", "NOT_PRESENT")
        },
        ["required"] = new[] { "value", "confidence", "source" }
    };

    private static Dictionary<string, object> ArrayOf(Dictionary<string, object> props, params string[] required) => new()
    {
        ["type"] = "ARRAY",
        ["items"] = new Dictionary<string, object>
        {
            ["type"] = "OBJECT", ["properties"] = props, ["required"] = required
        }
    };

    public static readonly Dictionary<string, object> Value = new()
    {
        ["type"] = "OBJECT",
        ["properties"] = new Dictionary<string, object>
        {
            ["detected_type"] = StringEnum("INVOICE", "PURCHASE_ORDER", "PAYMENT_VOUCHER", "BANK_RECORD", "OTHER"),
            ["unsupported_reason"] = Prop("STRING", nullable: true),
            ["vendor_name"] = Field("STRING"),
            ["vendor_tax_id"] = Field("STRING"),
            ["document_number"] = Field("STRING"),
            ["issue_date"] = Field("STRING"),
            ["total_amount"] = Field("NUMBER"),
            ["currency"] = Field("STRING"),
            ["upstream_reference_number"] = Field("STRING"),
            ["check_number"] = Field("STRING"),
            ["line_items"] = ArrayOf(new Dictionary<string, object>
            {
                ["description"] = Prop("STRING", true), ["quantity"] = Prop("NUMBER", true),
                ["unit_price"] = Prop("NUMBER", true)
            }, "description", "quantity", "unit_price"),
            ["extra_fields"] = ArrayOf(new Dictionary<string, object>
            {
                ["label"] = Prop("STRING"), ["value"] = Prop("STRING", true)
            }, "label", "value"),
            ["image_quality"] = StringEnum("CLEAR", "DEGRADED", "POOR")
        },
        ["required"] = new[]
        {
            "detected_type", "vendor_name", "vendor_tax_id", "document_number", "issue_date",
            "total_amount", "currency", "upstream_reference_number", "check_number", "line_items",
            "extra_fields", "image_quality"
        }
    };
    
    private static Dictionary<string, object> StringEnum(params string[] values) => new()
    {
        ["type"] = "STRING",
        ["enum"] = values
    };
}