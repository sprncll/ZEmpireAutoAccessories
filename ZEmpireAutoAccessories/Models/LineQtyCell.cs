namespace ZEmpireAutoAccessories.Models
{
    /// <summary>
    /// The Qty cell of a document's line, for Views/Shared/_LineQty: a box
    /// to change the count in place where the line is a counted product and
    /// the document is still open, plain text everywhere else.
    /// </summary>
    public sealed record LineQtyCell(
        string Controller,
        string DocField,
        int DocId,
        int DetailId,
        decimal Quantity,
        string? Unit,
        bool Editable);
}
