namespace EskipazarWpfStarter.Models;

public enum ReferenceEntityType
{
    Institution,
    Personnel,
    LetterTemplate
}

/// <summary>
/// Shared record shape for institution, personnel and letter-template directories.
/// Field labels are selected by ReferenceEntityType in the editor window.
/// </summary>
public sealed class ReferenceEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public ReferenceEntityType EntityType { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Info1 { get; set; } = string.Empty;
    public string Info2 { get; set; } = string.Empty;
    public string Info3 { get; set; } = string.Empty;
    public string Info4 { get; set; } = string.Empty;
    public string Info5 { get; set; } = string.Empty;
    public bool Option1 { get; set; }
    public bool Option2 { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;

    public string StatusText => IsActive ? "Aktif" : "Pasif";
}
