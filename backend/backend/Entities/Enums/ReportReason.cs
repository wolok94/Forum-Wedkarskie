namespace backend.Entities.Enums;

public enum ReportReason
{
    Spam,
    Abuse,      // treści obraźliwe / obelgi
    OffTopic,
    Illegal,    // treści niedozwolone
    Other       // inne – wymaga opisu
}