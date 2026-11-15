namespace Domain.Enums;

public enum AuditAction
{
    FieldCorrected,
    DocumentVerified,
    DocumentRejected,
    DiscrepancyResolved,
    DiscrepancyDismissed,
    DocumentsLinked,
    DocumentsUnlinked,
    UserDeactivated,
    UserActivated,
    DocumentReopened,
    LinkExclusionRemoved
}