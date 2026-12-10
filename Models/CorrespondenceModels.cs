namespace EskipazarWpfStarter.Models;

public sealed class CorrespondenceAttachment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string FileName { get; set; } = string.Empty;
    public string StoredPath { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public DateTime AddedAt { get; set; } = DateTime.Now;
    public string SizeText => SizeBytes < 1024 ? $"{SizeBytes} B" : $"{SizeBytes / 1024d:0.#} KB";
}

public sealed class IncomingCorrespondence
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string RegistrationNumber { get; set; } = string.Empty;
    public DateTime ReceivedDate { get; set; } = DateTime.Today;
    public Guid? SenderInstitutionId { get; set; }
    public string SenderInstitutionSnapshot { get; set; } = string.Empty;
    public string ExternalNumber { get; set; } = string.Empty;
    public DateTime? ExternalDate { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public Guid? AssignedPersonnelId { get; set; }
    public string AssignedPersonnelSnapshot { get; set; } = string.Empty;
    public string Status { get; set; } = "Kayıt Yapıldı";
    public string Notes { get; set; } = string.Empty;
    public List<CorrespondenceAttachment> Attachments { get; set; } = new();
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
    public string LinkDisplay => $"{RegistrationNumber} • {Subject}";
}

public sealed class OutgoingCorrespondence
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string RegistrationNumber { get; set; } = string.Empty;
    public DateTime DocumentDate { get; set; } = DateTime.Today;
    public Guid? RecipientInstitutionId { get; set; }
    public string RecipientInstitutionSnapshot { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public Guid? PreparedByPersonnelId { get; set; }
    public string PreparedBySnapshot { get; set; } = string.Empty;
    public Guid? RelatedIncomingId { get; set; }
    public string RelatedIncomingLabel { get; set; } = string.Empty;
    public string Status { get; set; } = "Taslak";
    public string Notes { get; set; } = string.Empty;
    public string ShipmentMethod { get; set; } = string.Empty;
    public string ShipmentReference { get; set; } = string.Empty;
    public DateTime? SentDate { get; set; }
    public List<CorrespondenceAttachment> Attachments { get; set; } = new();
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}
