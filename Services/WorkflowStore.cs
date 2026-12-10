using Microsoft.Data.Sqlite;
using EskipazarWpfStarter.Models;

namespace EskipazarWpfStarter.Services;

/// <summary>
/// Stores internal routing, paraf, review, return and approval workflow events.
/// These records are application workflow evidence only; they are not a legally valid e-signature.
/// </summary>
public sealed class WorkflowStore
{
    private readonly string _dbPath;

    public WorkflowStore()
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "EskipazarSYDV", "WpfStarter");
        Directory.CreateDirectory(folder);
        _dbPath = Path.Combine(folder, "documents.db");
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
CREATE TABLE IF NOT EXISTS WorkflowActions (
    Id TEXT PRIMARY KEY,
    DocumentId TEXT NOT NULL,
    Direction TEXT NOT NULL CHECK (Direction IN ('IN','OUT')),
    ActionType TEXT NOT NULL,
    FromStatus TEXT NOT NULL,
    ToStatus TEXT NOT NULL,
    TargetPersonnelId TEXT NULL,
    TargetPersonnelSnapshot TEXT NOT NULL DEFAULT '',
    Actor TEXT NOT NULL,
    Notes TEXT NOT NULL DEFAULT '',
    DueDate TEXT NULL,
    ActionDate TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS IX_WorkflowActions_Document
    ON WorkflowActions(Direction, DocumentId, ActionDate);
CREATE INDEX IF NOT EXISTS IX_WorkflowActions_Target
    ON WorkflowActions(TargetPersonnelId, ActionDate);
";
        command.ExecuteNonQuery();
    }

    public List<WorkflowDocumentItem> LoadDocuments(string direction, string search = "")
    {
        if (direction is not ("IN" or "OUT")) throw new ArgumentOutOfRangeException(nameof(direction));

        var correspondence = new CorrespondenceStore();
        var result = new List<WorkflowDocumentItem>();
        if (direction == "IN")
        {
            result.AddRange(correspondence.LoadIncoming(search).Select(x => new WorkflowDocumentItem
            {
                Id = x.Id, Direction = "IN", RegistrationNumber = x.RegistrationNumber,
                DocumentDate = x.ReceivedDate, Subject = x.Subject, Status = x.Status,
                ResponsiblePerson = x.AssignedPersonnelSnapshot
            }));
        }
        else
        {
            result.AddRange(correspondence.LoadOutgoing(search).Select(x => new WorkflowDocumentItem
            {
                Id = x.Id, Direction = "OUT", RegistrationNumber = x.RegistrationNumber,
                DocumentDate = x.DocumentDate, Subject = x.Subject, Status = x.Status,
                ResponsiblePerson = GetLatestTargetSnapshot("OUT", x.Id) is { Length: > 0 } target
                    ? target : x.PreparedBySnapshot
            }));
        }
        return result.OrderByDescending(x => x.DocumentDate).ThenBy(x => x.RegistrationNumber).ToList();
    }

    private string GetLatestTargetSnapshot(string direction, Guid documentId)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = @"SELECT TargetPersonnelSnapshot FROM WorkflowActions
WHERE Direction=$direction AND DocumentId=$document AND TargetPersonnelSnapshot<>''
ORDER BY ActionDate DESC LIMIT 1;";
        command.Parameters.AddWithValue("$direction", direction);
        command.Parameters.AddWithValue("$document", documentId.ToString());
        return Convert.ToString(command.ExecuteScalar()) ?? string.Empty;
    }

    public List<WorkflowActionRecord> GetHistory(string direction, Guid documentId)
    {
        if (direction is not ("IN" or "OUT")) throw new ArgumentOutOfRangeException(nameof(direction));
        var result = new List<WorkflowActionRecord>();
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = @"SELECT Id, ActionDate, ActionType, FromStatus, ToStatus,
TargetPersonnelSnapshot, Actor, Notes, DueDate
FROM WorkflowActions WHERE Direction=$direction AND DocumentId=$document
ORDER BY ActionDate DESC;";
        command.Parameters.AddWithValue("$direction", direction);
        command.Parameters.AddWithValue("$document", documentId.ToString());
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new WorkflowActionRecord
            {
                Id = Guid.Parse(reader.GetString(0)), ActionDate = DateTime.Parse(reader.GetString(1)),
                ActionType = reader.GetString(2), FromStatus = reader.GetString(3), ToStatus = reader.GetString(4),
                TargetPersonnelSnapshot = reader.GetString(5), Actor = reader.GetString(6), Notes = reader.GetString(7),
                DueDate = reader.IsDBNull(8) ? null : DateTime.Parse(reader.GetString(8))
            });
        }
        return result;
    }

    public string ApplyAction(string direction, Guid documentId, string actionType,
        ReferenceEntity? targetPersonnel, string actor, string notes, DateTime? dueDate)
    {
        if (direction is not ("IN" or "OUT")) throw new ArgumentOutOfRangeException(nameof(direction));
        if (string.IsNullOrWhiteSpace(actor)) throw new InvalidOperationException("İşlemi kaydeden bilgisi boş olamaz.");
        if (string.IsNullOrWhiteSpace(actionType)) throw new InvalidOperationException("İşlem türü seçilmelidir.");

        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        var currentStatus = ReadCurrentStatus(connection, transaction, direction, documentId);
        if (currentStatus is null) throw new InvalidOperationException("Seçilen evrak bulunamadı. Listeyi yenileyin.");

        var nextStatus = ResolveNextStatus(direction, currentStatus, actionType);
        var requiresPerson = actionType is "Havale Et" or "Parafa Gönder" or "Müdür İncelemesine Gönder";
        if (requiresPerson && targetPersonnel is null)
            throw new InvalidOperationException($"'{actionType}' işlemi için yönlendirilecek personel seçilmelidir.");

        var targetSnapshot = targetPersonnel is null ? string.Empty :
            string.IsNullOrWhiteSpace(targetPersonnel.Category) ? targetPersonnel.Name : $"{targetPersonnel.Name} – {targetPersonnel.Category}";
        var now = DateTime.Now;

        if (direction == "IN")
        {
            using var update = connection.CreateCommand();
            update.Transaction = transaction;
            update.CommandText = @"UPDATE IncomingDocuments
SET Status=$status,
    AssignedPersonnelId=CASE WHEN $targetId IS NULL THEN AssignedPersonnelId ELSE $targetId END,
    AssignedPersonnelSnapshot=CASE WHEN $targetId IS NULL THEN AssignedPersonnelSnapshot ELSE $targetSnapshot END,
    UpdatedAt=$updated
WHERE Id=$id;";
            update.Parameters.AddWithValue("$status", nextStatus);
            update.Parameters.AddWithValue("$targetId", targetPersonnel is null ? DBNull.Value : targetPersonnel.Id.ToString());
            update.Parameters.AddWithValue("$targetSnapshot", targetSnapshot);
            update.Parameters.AddWithValue("$updated", now.ToString("O"));
            update.Parameters.AddWithValue("$id", documentId.ToString());
            if (update.ExecuteNonQuery() != 1) throw new InvalidOperationException("Gelen evrak durumu güncellenemedi.");
        }
        else
        {
            using var update = connection.CreateCommand();
            update.Transaction = transaction;
            update.CommandText = "UPDATE OutgoingDocuments SET Status=$status, UpdatedAt=$updated WHERE Id=$id;";
            update.Parameters.AddWithValue("$status", nextStatus);
            update.Parameters.AddWithValue("$updated", now.ToString("O"));
            update.Parameters.AddWithValue("$id", documentId.ToString());
            if (update.ExecuteNonQuery() != 1) throw new InvalidOperationException("Giden evrak durumu güncellenemedi.");
        }

        using (var insert = connection.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText = @"INSERT INTO WorkflowActions
(Id,DocumentId,Direction,ActionType,FromStatus,ToStatus,TargetPersonnelId,TargetPersonnelSnapshot,Actor,Notes,DueDate,ActionDate)
VALUES($id,$document,$direction,$action,$from,$to,$targetId,$targetSnapshot,$actor,$notes,$due,$date);";
            insert.Parameters.AddWithValue("$id", Guid.NewGuid().ToString());
            insert.Parameters.AddWithValue("$document", documentId.ToString());
            insert.Parameters.AddWithValue("$direction", direction);
            insert.Parameters.AddWithValue("$action", actionType);
            insert.Parameters.AddWithValue("$from", currentStatus);
            insert.Parameters.AddWithValue("$to", nextStatus);
            insert.Parameters.AddWithValue("$targetId", targetPersonnel is null ? DBNull.Value : targetPersonnel.Id.ToString());
            insert.Parameters.AddWithValue("$targetSnapshot", targetSnapshot);
            insert.Parameters.AddWithValue("$actor", actor.Trim());
            insert.Parameters.AddWithValue("$notes", notes?.Trim() ?? string.Empty);
            insert.Parameters.AddWithValue("$due", dueDate.HasValue ? dueDate.Value.ToString("O") : DBNull.Value);
            insert.Parameters.AddWithValue("$date", now.ToString("O"));
            insert.ExecuteNonQuery();
        }

        transaction.Commit();
        return nextStatus;
    }

    private static string? ReadCurrentStatus(SqliteConnection connection, SqliteTransaction transaction, string direction, Guid id)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = direction == "IN"
            ? "SELECT Status FROM IncomingDocuments WHERE Id=$id;"
            : "SELECT Status FROM OutgoingDocuments WHERE Id=$id;";
        command.Parameters.AddWithValue("$id", id.ToString());
        return command.ExecuteScalar() as string;
    }

    private static string ResolveNextStatus(string direction, string currentStatus, string actionType)
    {
        if (actionType == "Not Ekle") return currentStatus;

        if (direction == "IN")
        {
            return actionType switch
            {
                "Havale Et" when currentStatus is "Kayıt Yapıldı" or "Havale Bekliyor" or "Personele Havale Edildi" or "İşlem Yapılıyor" or "İade Edildi" => "Personele Havale Edildi",
                "İşleme Al" when currentStatus is "Personele Havale Edildi" or "Havale Bekliyor" => "İşlem Yapılıyor",
                "Cevap Hazırlandı" when currentStatus is "İşlem Yapılıyor" => "Cevap Hazırlandı",
                "Tamamla" when currentStatus is "Cevap Hazırlandı" or "İşlem Yapılıyor" => "İşlem Tamamlandı",
                "İade Et" when currentStatus != "Arşivlendi" => "İade Edildi",
                "Arşivle" when currentStatus is "İşlem Tamamlandı" => "Arşivlendi",
                _ => throw new InvalidOperationException($"'{actionType}' işlemi '{currentStatus}' aşamasında uygulanamaz.")
            };
        }

        return actionType switch
        {
            "Parafa Gönder" when currentStatus is "Taslak" or "İade Edildi" => "Paraf Bekliyor",
            "Parafla" when currentStatus == "Paraf Bekliyor" => "Kontrolde",
            "Müdür İncelemesine Gönder" when currentStatus == "Kontrolde" => "Makam Onayında",
            "Onayı Kaydet" when currentStatus == "Makam Onayında" => "İmzalandı",
            "Gönderildi İşaretle" when currentStatus == "İmzalandı" => "Gönderildi",
            "İade Et" when currentStatus is not ("Gönderildi" or "Arşivlendi") => "İade Edildi",
            "Arşivle" when currentStatus == "Gönderildi" => "Arşivlendi",
            _ => throw new InvalidOperationException($"'{actionType}' işlemi '{currentStatus}' aşamasında uygulanamaz.")
        };
    }
}
