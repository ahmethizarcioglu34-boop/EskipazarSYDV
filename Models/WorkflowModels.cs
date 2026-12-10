namespace EskipazarWpfStarter.Models;

public sealed class WorkflowDocumentItem
{
    public Guid Id { get; set; }
    public string Direction { get; set; } = "IN";
    public string DirectionText => Direction == "IN" ? "Gelen" : "Giden";
    public string RegistrationNumber { get; set; } = string.Empty;
    public DateTime DocumentDate { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string ResponsiblePerson { get; set; } = string.Empty;
}

public sealed class WorkflowActionRecord
{
    public Guid Id { get; set; }
    public DateTime ActionDate { get; set; }
    public string ActionType { get; set; } = string.Empty;
    public string FromStatus { get; set; } = string.Empty;
    public string ToStatus { get; set; } = string.Empty;
    public string TargetPersonnelSnapshot { get; set; } = string.Empty;
    public string Actor { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public DateTime? DueDate { get; set; }
    public string StatusChangeText => string.Equals(FromStatus, ToStatus, StringComparison.Ordinal)
        ? ToStatus
        : $"{FromStatus} → {ToStatus}";
}
