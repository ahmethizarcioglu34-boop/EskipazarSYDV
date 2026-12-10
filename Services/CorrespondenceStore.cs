using Microsoft.Data.Sqlite;
using EskipazarWpfStarter.Models;

namespace EskipazarWpfStarter.Services;

/// <summary>Gelen/giden yazışmaları, ilişkileri ve ek dosyaları v7'nin ortak SQLite veritabanında saklar.</summary>
public sealed class CorrespondenceStore
{
    private readonly string _folder;
    private readonly string _dbPath;
    private readonly string _attachmentRoot;

    public CorrespondenceStore()
    {
        _folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EskipazarSYDV", "WpfStarter");
        Directory.CreateDirectory(_folder);
        _dbPath = Path.Combine(_folder, "documents.db");
        _attachmentRoot = Path.Combine(_folder, "CorrespondenceAttachments");
        Directory.CreateDirectory(_attachmentRoot);
        EnsureSchema();
    }

    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection($"Data Source={_dbPath};Default Timeout=20");
        connection.Open();
        using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys=ON; PRAGMA busy_timeout=20000;";
        pragma.ExecuteNonQuery();
        return connection;
    }

    private void EnsureSchema()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = @"
CREATE TABLE IF NOT EXISTS DocumentNumberSequences (
    Direction TEXT NOT NULL,
    Year INTEGER NOT NULL,
    LastNumber INTEGER NOT NULL DEFAULT 0,
    PRIMARY KEY (Direction, Year)
);
CREATE TABLE IF NOT EXISTS IncomingDocuments (
    Id TEXT PRIMARY KEY,
    RegistrationNumber TEXT NOT NULL UNIQUE,
    ReceivedDate TEXT NOT NULL,
    SenderInstitutionId TEXT NULL,
    SenderInstitutionSnapshot TEXT NOT NULL,
    ExternalNumber TEXT NOT NULL DEFAULT '',
    ExternalDate TEXT NULL,
    Subject TEXT NOT NULL,
    Summary TEXT NOT NULL DEFAULT '',
    AssignedPersonnelId TEXT NULL,
    AssignedPersonnelSnapshot TEXT NOT NULL DEFAULT '',
    Status TEXT NOT NULL DEFAULT 'Kayıt Yapıldı',
    Notes TEXT NOT NULL DEFAULT '',
    CreatedAt TEXT NOT NULL,
    UpdatedAt TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS OutgoingDocuments (
    Id TEXT PRIMARY KEY,
    RegistrationNumber TEXT NOT NULL UNIQUE,
    DocumentDate TEXT NOT NULL,
    RecipientInstitutionId TEXT NULL,
    RecipientInstitutionSnapshot TEXT NOT NULL,
    Subject TEXT NOT NULL,
    Content TEXT NOT NULL DEFAULT '',
    PreparedByPersonnelId TEXT NULL,
    PreparedBySnapshot TEXT NOT NULL DEFAULT '',
    Status TEXT NOT NULL DEFAULT 'Taslak',
    Notes TEXT NOT NULL DEFAULT '',
    ShipmentMethod TEXT NOT NULL DEFAULT '',
    ShipmentReference TEXT NOT NULL DEFAULT '',
    SentDate TEXT NULL,
    CreatedAt TEXT NOT NULL,
    UpdatedAt TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS DocumentRelations (
    IncomingDocumentId TEXT NOT NULL,
    OutgoingDocumentId TEXT NOT NULL,
    RelationType TEXT NOT NULL DEFAULT 'Cevap',
    CreatedAt TEXT NOT NULL,
    PRIMARY KEY (IncomingDocumentId, OutgoingDocumentId),
    FOREIGN KEY (IncomingDocumentId) REFERENCES IncomingDocuments(Id) ON DELETE CASCADE,
    FOREIGN KEY (OutgoingDocumentId) REFERENCES OutgoingDocuments(Id) ON DELETE CASCADE
);
CREATE TABLE IF NOT EXISTS CorrespondenceAttachments (
    Id TEXT PRIMARY KEY,
    OwnerType TEXT NOT NULL CHECK (OwnerType IN ('IN','OUT')),
    OwnerId TEXT NOT NULL,
    FileName TEXT NOT NULL,
    StoredPath TEXT NOT NULL,
    SizeBytes INTEGER NOT NULL,
    AddedAt TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS IX_Incoming_ReceivedDate ON IncomingDocuments(ReceivedDate);
CREATE INDEX IF NOT EXISTS IX_Incoming_Subject ON IncomingDocuments(Subject);
CREATE INDEX IF NOT EXISTS IX_Outgoing_DocumentDate ON OutgoingDocuments(DocumentDate);
CREATE INDEX IF NOT EXISTS IX_Outgoing_Subject ON OutgoingDocuments(Subject);
CREATE INDEX IF NOT EXISTS IX_DocumentRelations_Outgoing ON DocumentRelations(OutgoingDocumentId);
CREATE INDEX IF NOT EXISTS IX_CorrespondenceAttachments_Owner ON CorrespondenceAttachments(OwnerType, OwnerId);";
        command.ExecuteNonQuery();
    }

    private static string NextNumber(SqliteConnection connection, SqliteTransaction transaction, string direction, DateTime date)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"
INSERT INTO DocumentNumberSequences(Direction, Year, LastNumber)
VALUES($direction, $year, 1)
ON CONFLICT(Direction, Year)
DO UPDATE SET LastNumber = LastNumber + 1
RETURNING LastNumber;";
        command.Parameters.AddWithValue("$direction", direction);
        command.Parameters.AddWithValue("$year", date.Year);
        var number = Convert.ToInt32(command.ExecuteScalar());
        var prefix = direction == "IN" ? "G" : "C";
        return $"{prefix}-{date.Year}-{number:000000}";
    }

    public List<IncomingCorrespondence> LoadIncoming(string search = "")
    {
        var result = new List<IncomingCorrespondence>();
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = @"SELECT Id, RegistrationNumber, ReceivedDate, SenderInstitutionId, SenderInstitutionSnapshot,
ExternalNumber, ExternalDate, Subject, Summary, AssignedPersonnelId, AssignedPersonnelSnapshot, Status, Notes, CreatedAt, UpdatedAt
FROM IncomingDocuments
WHERE $search='' OR RegistrationNumber LIKE $like OR SenderInstitutionSnapshot LIKE $like OR ExternalNumber LIKE $like
OR Subject LIKE $like OR Summary LIKE $like OR AssignedPersonnelSnapshot LIKE $like OR Status LIKE $like
ORDER BY ReceivedDate DESC, RegistrationNumber DESC;";
        AddSearchParameters(command, search);
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                result.Add(new IncomingCorrespondence
                {
                    Id = Guid.Parse(reader.GetString(0)), RegistrationNumber = reader.GetString(1),
                    ReceivedDate = DateTime.Parse(reader.GetString(2)), SenderInstitutionId = ReadNullableGuid(reader, 3),
                    SenderInstitutionSnapshot = reader.GetString(4), ExternalNumber = reader.GetString(5),
                    ExternalDate = reader.IsDBNull(6) ? null : DateTime.Parse(reader.GetString(6)),
                    Subject = reader.GetString(7), Summary = reader.GetString(8), AssignedPersonnelId = ReadNullableGuid(reader, 9),
                    AssignedPersonnelSnapshot = reader.GetString(10), Status = reader.GetString(11), Notes = reader.GetString(12),
                    CreatedAt = DateTime.Parse(reader.GetString(13)), UpdatedAt = DateTime.Parse(reader.GetString(14))
                });
            }
        }
        foreach (var item in result) item.Attachments = LoadAttachments(connection, "IN", item.Id);
        return result;
    }

    public List<OutgoingCorrespondence> LoadOutgoing(string search = "")
    {
        var result = new List<OutgoingCorrespondence>();
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = @"SELECT o.Id, o.RegistrationNumber, o.DocumentDate, o.RecipientInstitutionId,
o.RecipientInstitutionSnapshot, o.Subject, o.Content, o.PreparedByPersonnelId, o.PreparedBySnapshot,
o.Status, o.Notes, o.ShipmentMethod, o.ShipmentReference, o.SentDate, o.CreatedAt, o.UpdatedAt,
r.IncomingDocumentId, COALESCE(i.RegistrationNumber || ' • ' || i.Subject, '')
FROM OutgoingDocuments o
LEFT JOIN DocumentRelations r ON r.OutgoingDocumentId=o.Id
LEFT JOIN IncomingDocuments i ON i.Id=r.IncomingDocumentId
WHERE $search='' OR o.RegistrationNumber LIKE $like OR o.RecipientInstitutionSnapshot LIKE $like
OR o.Subject LIKE $like OR o.Content LIKE $like OR o.PreparedBySnapshot LIKE $like OR o.Status LIKE $like
OR COALESCE(i.RegistrationNumber || ' ' || i.Subject, '') LIKE $like
ORDER BY o.DocumentDate DESC, o.RegistrationNumber DESC;";
        AddSearchParameters(command, search);
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                result.Add(new OutgoingCorrespondence
                {
                    Id = Guid.Parse(reader.GetString(0)), RegistrationNumber = reader.GetString(1),
                    DocumentDate = DateTime.Parse(reader.GetString(2)), RecipientInstitutionId = ReadNullableGuid(reader, 3),
                    RecipientInstitutionSnapshot = reader.GetString(4), Subject = reader.GetString(5), Content = reader.GetString(6),
                    PreparedByPersonnelId = ReadNullableGuid(reader, 7), PreparedBySnapshot = reader.GetString(8),
                    Status = reader.GetString(9), Notes = reader.GetString(10), ShipmentMethod = reader.GetString(11),
                    ShipmentReference = reader.GetString(12), SentDate = reader.IsDBNull(13) ? null : DateTime.Parse(reader.GetString(13)),
                    CreatedAt = DateTime.Parse(reader.GetString(14)), UpdatedAt = DateTime.Parse(reader.GetString(15)),
                    RelatedIncomingId = ReadNullableGuid(reader, 16), RelatedIncomingLabel = reader.GetString(17)
                });
            }
        }
        foreach (var item in result) item.Attachments = LoadAttachments(connection, "OUT", item.Id);
        return result;
    }

    private static void AddSearchParameters(SqliteCommand command, string search)
    {
        var value = search.Trim();
        command.Parameters.AddWithValue("$search", value);
        command.Parameters.AddWithValue("$like", $"%{value}%");
    }

    private static Guid? ReadNullableGuid(SqliteDataReader reader, int ordinal)
        => reader.IsDBNull(ordinal) || string.IsNullOrWhiteSpace(reader.GetString(ordinal)) ? null : Guid.Parse(reader.GetString(ordinal));

    private List<CorrespondenceAttachment> LoadAttachments(SqliteConnection connection, string ownerType, Guid ownerId)
    {
        var result = new List<CorrespondenceAttachment>();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id,FileName,StoredPath,SizeBytes,AddedAt FROM CorrespondenceAttachments WHERE OwnerType=$type AND OwnerId=$owner ORDER BY AddedAt;";
        command.Parameters.AddWithValue("$type", ownerType);
        command.Parameters.AddWithValue("$owner", ownerId.ToString());
        using var reader = command.ExecuteReader();
        while (reader.Read())
            result.Add(new CorrespondenceAttachment
            {
                Id = Guid.Parse(reader.GetString(0)), FileName = reader.GetString(1), StoredPath = reader.GetString(2),
                SizeBytes = reader.GetInt64(3), AddedAt = DateTime.Parse(reader.GetString(4))
            });
        return result;
    }

    public void SaveIncoming(IncomingCorrespondence item)
    {
        if (string.IsNullOrWhiteSpace(item.Subject)) throw new InvalidOperationException("Gelen evrak konusu boş bırakılamaz.");
        if (string.IsNullOrWhiteSpace(item.SenderInstitutionSnapshot)) throw new InvalidOperationException("Gönderen kurum seçilmelidir.");
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        if (string.IsNullOrWhiteSpace(item.RegistrationNumber)) item.RegistrationNumber = NextNumber(connection, transaction, "IN", item.ReceivedDate);
        item.UpdatedAt = DateTime.Now;
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = @"INSERT INTO IncomingDocuments
(Id,RegistrationNumber,ReceivedDate,SenderInstitutionId,SenderInstitutionSnapshot,ExternalNumber,ExternalDate,Subject,Summary,AssignedPersonnelId,AssignedPersonnelSnapshot,Status,Notes,CreatedAt,UpdatedAt)
VALUES($id,$number,$date,$institutionId,$institution,$externalNumber,$externalDate,$subject,$summary,$personnelId,$personnel,$status,$notes,$created,$updated)
ON CONFLICT(Id) DO UPDATE SET RegistrationNumber=excluded.RegistrationNumber,ReceivedDate=excluded.ReceivedDate,
SenderInstitutionId=excluded.SenderInstitutionId,SenderInstitutionSnapshot=excluded.SenderInstitutionSnapshot,
ExternalNumber=excluded.ExternalNumber,ExternalDate=excluded.ExternalDate,Subject=excluded.Subject,Summary=excluded.Summary,
AssignedPersonnelId=excluded.AssignedPersonnelId,AssignedPersonnelSnapshot=excluded.AssignedPersonnelSnapshot,
Status=excluded.Status,Notes=excluded.Notes,UpdatedAt=excluded.UpdatedAt;";
            command.Parameters.AddWithValue("$id", item.Id.ToString()); command.Parameters.AddWithValue("$number", item.RegistrationNumber);
            command.Parameters.AddWithValue("$date", item.ReceivedDate.ToString("O")); command.Parameters.AddWithValue("$institutionId", DbValue(item.SenderInstitutionId));
            command.Parameters.AddWithValue("$institution", item.SenderInstitutionSnapshot); command.Parameters.AddWithValue("$externalNumber", item.ExternalNumber ?? "");
            command.Parameters.AddWithValue("$externalDate", DbValue(item.ExternalDate?.ToString("O"))); command.Parameters.AddWithValue("$subject", item.Subject.Trim());
            command.Parameters.AddWithValue("$summary", item.Summary ?? ""); command.Parameters.AddWithValue("$personnelId", DbValue(item.AssignedPersonnelId));
            command.Parameters.AddWithValue("$personnel", item.AssignedPersonnelSnapshot ?? ""); command.Parameters.AddWithValue("$status", item.Status);
            command.Parameters.AddWithValue("$notes", item.Notes ?? ""); command.Parameters.AddWithValue("$created", item.CreatedAt.ToString("O"));
            command.Parameters.AddWithValue("$updated", item.UpdatedAt.ToString("O")); command.ExecuteNonQuery();
        }
        SaveAttachments(connection, transaction, "IN", item.Id, item.Attachments);
        transaction.Commit();
    }

    public void SaveOutgoing(OutgoingCorrespondence item)
    {
        if (string.IsNullOrWhiteSpace(item.Subject)) throw new InvalidOperationException("Giden evrak konusu boş bırakılamaz.");
        if (string.IsNullOrWhiteSpace(item.RecipientInstitutionSnapshot)) throw new InvalidOperationException("Muhatap kurum seçilmelidir.");
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        if (string.IsNullOrWhiteSpace(item.RegistrationNumber)) item.RegistrationNumber = NextNumber(connection, transaction, "OUT", item.DocumentDate);
        item.UpdatedAt = DateTime.Now;
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = @"INSERT INTO OutgoingDocuments
(Id,RegistrationNumber,DocumentDate,RecipientInstitutionId,RecipientInstitutionSnapshot,Subject,Content,PreparedByPersonnelId,PreparedBySnapshot,Status,Notes,ShipmentMethod,ShipmentReference,SentDate,CreatedAt,UpdatedAt)
VALUES($id,$number,$date,$institutionId,$institution,$subject,$content,$personnelId,$personnel,$status,$notes,$method,$reference,$sentDate,$created,$updated)
ON CONFLICT(Id) DO UPDATE SET RegistrationNumber=excluded.RegistrationNumber,DocumentDate=excluded.DocumentDate,
RecipientInstitutionId=excluded.RecipientInstitutionId,RecipientInstitutionSnapshot=excluded.RecipientInstitutionSnapshot,
Subject=excluded.Subject,Content=excluded.Content,PreparedByPersonnelId=excluded.PreparedByPersonnelId,
PreparedBySnapshot=excluded.PreparedBySnapshot,Status=excluded.Status,Notes=excluded.Notes,
ShipmentMethod=excluded.ShipmentMethod,ShipmentReference=excluded.ShipmentReference,SentDate=excluded.SentDate,UpdatedAt=excluded.UpdatedAt;";
            command.Parameters.AddWithValue("$id", item.Id.ToString()); command.Parameters.AddWithValue("$number", item.RegistrationNumber);
            command.Parameters.AddWithValue("$date", item.DocumentDate.ToString("O")); command.Parameters.AddWithValue("$institutionId", DbValue(item.RecipientInstitutionId));
            command.Parameters.AddWithValue("$institution", item.RecipientInstitutionSnapshot); command.Parameters.AddWithValue("$subject", item.Subject.Trim());
            command.Parameters.AddWithValue("$content", item.Content ?? ""); command.Parameters.AddWithValue("$personnelId", DbValue(item.PreparedByPersonnelId));
            command.Parameters.AddWithValue("$personnel", item.PreparedBySnapshot ?? ""); command.Parameters.AddWithValue("$status", item.Status);
            command.Parameters.AddWithValue("$notes", item.Notes ?? ""); command.Parameters.AddWithValue("$method", item.ShipmentMethod ?? "");
            command.Parameters.AddWithValue("$reference", item.ShipmentReference ?? ""); command.Parameters.AddWithValue("$sentDate", DbValue(item.SentDate?.ToString("O")));
            command.Parameters.AddWithValue("$created", item.CreatedAt.ToString("O")); command.Parameters.AddWithValue("$updated", item.UpdatedAt.ToString("O"));
            command.ExecuteNonQuery();
        }
        using (var removeRelation = connection.CreateCommand())
        {
            removeRelation.Transaction = transaction;
            removeRelation.CommandText = "DELETE FROM DocumentRelations WHERE OutgoingDocumentId=$outgoing;";
            removeRelation.Parameters.AddWithValue("$outgoing", item.Id.ToString());
            removeRelation.ExecuteNonQuery();
        }
        if (item.RelatedIncomingId.HasValue)
        {
            using var relation = connection.CreateCommand();
            relation.Transaction = transaction;
            relation.CommandText = "INSERT INTO DocumentRelations(IncomingDocumentId,OutgoingDocumentId,RelationType,CreatedAt) VALUES($incoming,$outgoing,'Cevap',$created);";
            relation.Parameters.AddWithValue("$incoming", item.RelatedIncomingId.Value.ToString());
            relation.Parameters.AddWithValue("$outgoing", item.Id.ToString());
            relation.Parameters.AddWithValue("$created", DateTime.Now.ToString("O"));
            relation.ExecuteNonQuery();
        }
        SaveAttachments(connection, transaction, "OUT", item.Id, item.Attachments);
        transaction.Commit();
    }

    private static object DbValue(Guid? value) => value.HasValue ? (object)value.Value.ToString() : DBNull.Value;
    private static object DbValue(string? value) => string.IsNullOrWhiteSpace(value) ? (object)DBNull.Value : value;

    private static void SaveAttachments(SqliteConnection connection, SqliteTransaction transaction, string ownerType,
        Guid ownerId, IEnumerable<CorrespondenceAttachment> attachments)
    {
        using (var remove = connection.CreateCommand())
        {
            remove.Transaction = transaction;
            remove.CommandText = "DELETE FROM CorrespondenceAttachments WHERE OwnerType=$type AND OwnerId=$owner;";
            remove.Parameters.AddWithValue("$type", ownerType); remove.Parameters.AddWithValue("$owner", ownerId.ToString());
            remove.ExecuteNonQuery();
        }
        foreach (var attachment in attachments)
        {
            using var add = connection.CreateCommand(); add.Transaction = transaction;
            add.CommandText = "INSERT INTO CorrespondenceAttachments(Id,OwnerType,OwnerId,FileName,StoredPath,SizeBytes,AddedAt) VALUES($id,$type,$owner,$name,$path,$size,$added);";
            add.Parameters.AddWithValue("$id", attachment.Id.ToString()); add.Parameters.AddWithValue("$type", ownerType);
            add.Parameters.AddWithValue("$owner", ownerId.ToString()); add.Parameters.AddWithValue("$name", attachment.FileName);
            add.Parameters.AddWithValue("$path", attachment.StoredPath); add.Parameters.AddWithValue("$size", attachment.SizeBytes);
            add.Parameters.AddWithValue("$added", attachment.AddedAt.ToString("O")); add.ExecuteNonQuery();
        }
    }

    public string CopyAttachment(string sourcePath, string ownerType, Guid ownerId)
    {
        if (ownerType is not ("IN" or "OUT")) throw new ArgumentOutOfRangeException(nameof(ownerType));
        if (!File.Exists(sourcePath)) throw new FileNotFoundException("Seçilen dosya bulunamadı.", sourcePath);
        var folder = Path.Combine(_attachmentRoot, ownerType, ownerId.ToString("N"));
        Directory.CreateDirectory(folder);
        var safeName = Path.GetFileName(sourcePath);
        var destination = Path.Combine(folder, $"{Guid.NewGuid():N}_{safeName}");
        File.Copy(sourcePath, destination, false);
        return destination;
    }

    public static void DeleteAttachmentFile(CorrespondenceAttachment attachment)
    {
        try { if (File.Exists(attachment.StoredPath)) File.Delete(attachment.StoredPath); }
        catch (IOException) { /* DB kayıt kaldırma işlemi ayrı yürütülür; dosya gerekirse bakım sırasında temizlenir. */ }
        catch (UnauthorizedAccessException) { }
    }
}
