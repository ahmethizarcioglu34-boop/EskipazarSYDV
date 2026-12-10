namespace EskipazarWpfStarter.Models;

public class OfficialDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Number { get; set; } = "";
    public DateTime Date { get; set; } = DateTime.Today;
    public string Subject { get; set; } = "";
    public string Recipient { get; set; } = "";
    public string Content { get; set; } = "";
    public string Status { get; set; } = "Taslak";
    public string PreparedBy { get; set; } = "";
    public string Notes { get; set; } = "";
    public List<DocumentAttachment> Attachments { get; set; } = new();
}

public class DocumentAttachment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string FileName { get; set; } = "";
    public string StoredPath { get; set; } = "";
    public long SizeBytes { get; set; }
    public DateTime AddedAt { get; set; } = DateTime.Now;
}

public class DocumentActivity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DocumentId { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public string Action { get; set; } = "";
    public string Details { get; set; } = "";
    public string Actor { get; set; } = "";
}
