using System.Text.Json;
using Microsoft.Data.Sqlite;
using EskipazarWpfStarter.Models;

namespace EskipazarWpfStarter.Services;

public sealed class DocumentStore
{
    private readonly string _folder;
    private readonly string _dbPath;
    private readonly string _legacyJsonPath;
    private readonly string _attachmentFolder;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public DocumentStore()
    {
        _folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EskipazarSYDV", "WpfStarter");
        Directory.CreateDirectory(_folder);
        _dbPath = Path.Combine(_folder, "documents.db");
        _legacyJsonPath = Path.Combine(_folder, "documents.json");
        _attachmentFolder = Path.Combine(_folder, "Attachments");
        Directory.CreateDirectory(_attachmentFolder);
        InitializeDatabase();
        MigrateLegacyJsonIfNeeded();
    }

    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection($"Data Source={_dbPath}");
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "PRAGMA foreign_keys = ON;";
        cmd.ExecuteNonQuery();
        return connection;
    }

    private void InitializeDatabase()
    {
        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"CREATE TABLE IF NOT EXISTS Documents (
            Id TEXT PRIMARY KEY, Number TEXT NOT NULL, Date TEXT NOT NULL, Subject TEXT NOT NULL,
            Recipient TEXT NOT NULL, Content TEXT NOT NULL, Status TEXT NOT NULL, PreparedBy TEXT NOT NULL, Notes TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS Attachments (
            Id TEXT PRIMARY KEY, DocumentId TEXT NOT NULL, FileName TEXT NOT NULL, StoredPath TEXT NOT NULL,
            SizeBytes INTEGER NOT NULL, AddedAt TEXT NOT NULL,
            FOREIGN KEY(DocumentId) REFERENCES Documents(Id) ON DELETE CASCADE);
            CREATE TABLE IF NOT EXISTS Activities (
            Id TEXT PRIMARY KEY, DocumentId TEXT NOT NULL, Timestamp TEXT NOT NULL, Action TEXT NOT NULL,
            Details TEXT NOT NULL, Actor TEXT NOT NULL,
            FOREIGN KEY(DocumentId) REFERENCES Documents(Id) ON DELETE CASCADE);";
        cmd.ExecuteNonQuery();
    }

    private void MigrateLegacyJsonIfNeeded()
    {
        using var connection = OpenConnection();
        using var check = connection.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM Documents;";
        if (Convert.ToInt64(check.ExecuteScalar()) > 0 || !File.Exists(_legacyJsonPath)) return;
        try
        {
            var old = JsonSerializer.Deserialize<List<OfficialDocument>>(File.ReadAllText(_legacyJsonPath), JsonOptions);
            if (old is { Count: > 0 }) Save(old);
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(_folder, $"documents_migration_error_{DateTime.Now:yyyyMMdd_HHmmss}.txt"), ex.ToString());
        }
    }

    public List<OfficialDocument> Load()
    {
        var documents = new List<OfficialDocument>();
        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT Id, Number, Date, Subject, Recipient, Content, Status, PreparedBy, Notes FROM Documents ORDER BY Date DESC;";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            documents.Add(new OfficialDocument
            {
                Id = Guid.Parse(reader.GetString(0)), Number = reader.GetString(1),
                Date = DateTime.Parse(reader.GetString(2)), Subject = reader.GetString(3),
                Recipient = reader.GetString(4), Content = reader.GetString(5), Status = reader.GetString(6),
                PreparedBy = reader.GetString(7), Notes = reader.GetString(8)
            });
        }
        reader.Close();
        foreach (var doc in documents)
        {
            using var attachmentCmd = connection.CreateCommand();
            attachmentCmd.CommandText = "SELECT Id, FileName, StoredPath, SizeBytes, AddedAt FROM Attachments WHERE DocumentId=$doc ORDER BY AddedAt;";
            attachmentCmd.Parameters.AddWithValue("$doc", doc.Id.ToString());
            using var attachmentReader = attachmentCmd.ExecuteReader();
            while (attachmentReader.Read())
                doc.Attachments.Add(new DocumentAttachment
                {
                    Id = Guid.Parse(attachmentReader.GetString(0)), FileName = attachmentReader.GetString(1),
                    StoredPath = attachmentReader.GetString(2), SizeBytes = attachmentReader.GetInt64(3),
                    AddedAt = DateTime.Parse(attachmentReader.GetString(4))
                });
        }
        return documents;
    }

    public void Save(IEnumerable<OfficialDocument> documents)
    {
        var items = documents.ToList();
        var keepIds = items.Select(x => x.Id.ToString()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();

        // Remove only documents that were intentionally removed from the collection.
        var existingIds = new List<string>();
        using (var existing = connection.CreateCommand())
        {
            existing.Transaction = transaction;
            existing.CommandText = "SELECT Id FROM Documents;";
            using var reader = existing.ExecuteReader();
            while (reader.Read()) existingIds.Add(reader.GetString(0));
        }
        foreach (var id in existingIds.Where(id => !keepIds.Contains(id)))
        {
            using var delete = connection.CreateCommand();
            delete.Transaction = transaction;
            delete.CommandText = "DELETE FROM Documents WHERE Id=$id;";
            delete.Parameters.AddWithValue("$id", id);
            delete.ExecuteNonQuery();
        }

        foreach (var doc in items)
        {
            using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = @"INSERT INTO Documents(Id,Number,Date,Subject,Recipient,Content,Status,PreparedBy,Notes)
                VALUES($id,$number,$date,$subject,$recipient,$content,$status,$prepared,$notes)
                ON CONFLICT(Id) DO UPDATE SET Number=excluded.Number, Date=excluded.Date, Subject=excluded.Subject,
                Recipient=excluded.Recipient, Content=excluded.Content, Status=excluded.Status,
                PreparedBy=excluded.PreparedBy, Notes=excluded.Notes;";
            cmd.Parameters.AddWithValue("$id", doc.Id.ToString()); cmd.Parameters.AddWithValue("$number", doc.Number);
            cmd.Parameters.AddWithValue("$date", doc.Date.ToString("O")); cmd.Parameters.AddWithValue("$subject", doc.Subject);
            cmd.Parameters.AddWithValue("$recipient", doc.Recipient); cmd.Parameters.AddWithValue("$content", doc.Content);
            cmd.Parameters.AddWithValue("$status", doc.Status); cmd.Parameters.AddWithValue("$prepared", doc.PreparedBy);
            cmd.Parameters.AddWithValue("$notes", doc.Notes); cmd.ExecuteNonQuery();

            using (var removeAttachments = connection.CreateCommand())
            {
                removeAttachments.Transaction = transaction;
                removeAttachments.CommandText = "DELETE FROM Attachments WHERE DocumentId=$doc;";
                removeAttachments.Parameters.AddWithValue("$doc", doc.Id.ToString());
                removeAttachments.ExecuteNonQuery();
            }
            foreach (var attachment in doc.Attachments)
            {
                using var a = connection.CreateCommand(); a.Transaction = transaction;
                a.CommandText = "INSERT INTO Attachments(Id,DocumentId,FileName,StoredPath,SizeBytes,AddedAt) VALUES($id,$doc,$name,$path,$size,$added);";
                a.Parameters.AddWithValue("$id", attachment.Id.ToString()); a.Parameters.AddWithValue("$doc", doc.Id.ToString());
                a.Parameters.AddWithValue("$name", attachment.FileName); a.Parameters.AddWithValue("$path", attachment.StoredPath);
                a.Parameters.AddWithValue("$size", attachment.SizeBytes); a.Parameters.AddWithValue("$added", attachment.AddedAt.ToString("O")); a.ExecuteNonQuery();
            }
        }
        transaction.Commit();
    }

    public void CreateFullBackup(string destinationPath)
    {
        if (File.Exists(destinationPath)) File.Delete(destinationPath);
        System.IO.Compression.ZipFile.CreateFromDirectory(_folder, destinationPath,
            System.IO.Compression.CompressionLevel.Optimal, includeBaseDirectory: false);
    }

    public void RestoreFullBackup(string archivePath)
    {
        var temp = Path.Combine(Path.GetTempPath(), "EskipazarRestore_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            System.IO.Compression.ZipFile.ExtractToDirectory(archivePath, temp);
            var restoredDb = Path.Combine(temp, "documents.db");
            var restoredAttachments = Path.Combine(temp, "Attachments");
            var restoredCorrespondenceAttachments = Path.Combine(temp, "CorrespondenceAttachments");
            var correspondenceAttachmentFolder = Path.Combine(_folder, "CorrespondenceAttachments");
            if (!File.Exists(restoredDb)) throw new InvalidDataException("Yedekte documents.db bulunamadı.");
            using (var test = new SqliteConnection($"Data Source={restoredDb};Mode=ReadOnly"))
            {
                test.Open();
                using var integrity = test.CreateCommand();
                integrity.CommandText = "PRAGMA integrity_check;";
                if (!string.Equals(Convert.ToString(integrity.ExecuteScalar()), "ok", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Yedek veritabanı bütünlük kontrolünden geçmedi.");
            }

            var safetyDb = Path.Combine(_folder, $"documents_before_restore_{DateTime.Now:yyyyMMdd_HHmmss}.db");
            if (File.Exists(_dbPath)) File.Copy(_dbPath, safetyDb, false);
            File.Copy(restoredDb, _dbPath, true);
            if (Directory.Exists(_attachmentFolder)) Directory.Delete(_attachmentFolder, true);
            Directory.CreateDirectory(_attachmentFolder);
            if (Directory.Exists(restoredAttachments))
                CopyDirectory(restoredAttachments, _attachmentFolder);

            if (Directory.Exists(correspondenceAttachmentFolder)) Directory.Delete(correspondenceAttachmentFolder, true);
            Directory.CreateDirectory(correspondenceAttachmentFolder);
            if (Directory.Exists(restoredCorrespondenceAttachments))
                CopyDirectory(restoredCorrespondenceAttachments, correspondenceAttachmentFolder);

            // Stored paths in a ZIP may refer to another Windows profile or computer.
            using var updateConnection = OpenConnection();
            using var updateTransaction = updateConnection.BeginTransaction();
            using var selectAttachments = updateConnection.CreateCommand();
            selectAttachments.Transaction = updateTransaction;
            selectAttachments.CommandText = "SELECT Id,DocumentId,StoredPath FROM Attachments;";
            var attachmentRows = new List<(string Id, string DocumentId, string OldPath)>();
            using (var reader = selectAttachments.ExecuteReader())
                while (reader.Read()) attachmentRows.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2)));
            foreach (var row in attachmentRows)
            {
                var newPath = Path.Combine(_attachmentFolder, Guid.Parse(row.DocumentId).ToString("N"), Path.GetFileName(row.OldPath));
                using var update = updateConnection.CreateCommand();
                update.Transaction = updateTransaction;
                update.CommandText = "UPDATE Attachments SET StoredPath=$path WHERE Id=$id;";
                update.Parameters.AddWithValue("$path", newPath);
                update.Parameters.AddWithValue("$id", row.Id);
                update.ExecuteNonQuery();
            }
            // v8 correspondence attachments are also stored with absolute paths; rewrite them after restore.
            using (var ensureCorrespondenceTable = updateConnection.CreateCommand())
            {
                ensureCorrespondenceTable.Transaction = updateTransaction;
                ensureCorrespondenceTable.CommandText = @"CREATE TABLE IF NOT EXISTS CorrespondenceAttachments (
                    Id TEXT PRIMARY KEY, OwnerType TEXT NOT NULL, OwnerId TEXT NOT NULL, FileName TEXT NOT NULL,
                    StoredPath TEXT NOT NULL, SizeBytes INTEGER NOT NULL, AddedAt TEXT NOT NULL);";
                ensureCorrespondenceTable.ExecuteNonQuery();
            }
            var correspondenceRows = new List<(string Id, string OwnerType, string OwnerId, string OldPath)>();
            using (var selectCorrespondence = updateConnection.CreateCommand())
            {
                selectCorrespondence.Transaction = updateTransaction;
                selectCorrespondence.CommandText = "SELECT Id,OwnerType,OwnerId,StoredPath FROM CorrespondenceAttachments;";
                using var reader = selectCorrespondence.ExecuteReader();
                while (reader.Read()) correspondenceRows.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3)));
            }
            foreach (var row in correspondenceRows)
            {
                var newPath = Path.Combine(correspondenceAttachmentFolder, row.OwnerType, Guid.Parse(row.OwnerId).ToString("N"), Path.GetFileName(row.OldPath));
                using var update = updateConnection.CreateCommand();
                update.Transaction = updateTransaction;
                update.CommandText = "UPDATE CorrespondenceAttachments SET StoredPath=$path WHERE Id=$id;";
                update.Parameters.AddWithValue("$path", newPath);
                update.Parameters.AddWithValue("$id", row.Id);
                update.ExecuteNonQuery();
            }
            updateTransaction.Commit();
        }
        finally
        {
            try { Directory.Delete(temp, true); } catch { }
        }
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
        foreach (var directory in Directory.GetDirectories(source))
            CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
    }

    public string CopyAttachment(string sourcePath, Guid documentId)
    {
        var folder = Path.Combine(_attachmentFolder, documentId.ToString("N"));
        Directory.CreateDirectory(folder);
        var destination = Path.Combine(folder, $"{Guid.NewGuid():N}_{Path.GetFileName(sourcePath)}");
        File.Copy(sourcePath, destination, false);
        return destination;
    }

    public void AddActivity(Guid documentId, string action, string details, string actor)
    {
        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"INSERT INTO Activities(Id,DocumentId,Timestamp,Action,Details,Actor)
            VALUES($id,$doc,$time,$action,$details,$actor);";
        cmd.Parameters.AddWithValue("$id", Guid.NewGuid().ToString());
        cmd.Parameters.AddWithValue("$doc", documentId.ToString());
        cmd.Parameters.AddWithValue("$time", DateTime.Now.ToString("O"));
        cmd.Parameters.AddWithValue("$action", action);
        cmd.Parameters.AddWithValue("$details", details);
        cmd.Parameters.AddWithValue("$actor", actor);
        cmd.ExecuteNonQuery();
    }

    public List<DocumentActivity> GetActivities(Guid documentId)
    {
        var result = new List<DocumentActivity>();
        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"SELECT Id,DocumentId,Timestamp,Action,Details,Actor FROM Activities
            WHERE DocumentId=$doc ORDER BY Timestamp DESC LIMIT 100;";
        cmd.Parameters.AddWithValue("$doc", documentId.ToString());
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            result.Add(new DocumentActivity
            {
                Id = Guid.Parse(reader.GetString(0)), DocumentId = Guid.Parse(reader.GetString(1)),
                Timestamp = DateTime.Parse(reader.GetString(2)), Action = reader.GetString(3),
                Details = reader.GetString(4), Actor = reader.GetString(5)
            });
        return result;
    }


    public List<DocumentActivity> GetAllActivities()
    {
        var result = new List<DocumentActivity>();
        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"SELECT Id,DocumentId,Timestamp,Action,Details,Actor FROM Activities ORDER BY Timestamp DESC;";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            result.Add(new DocumentActivity
            {
                Id = Guid.Parse(reader.GetString(0)), DocumentId = Guid.Parse(reader.GetString(1)),
                Timestamp = DateTime.Parse(reader.GetString(2)), Action = reader.GetString(3),
                Details = reader.GetString(4), Actor = reader.GetString(5)
            });
        return result;
    }

    public void DeleteAttachmentFolder(Guid documentId)
    {
        var folder = Path.Combine(_attachmentFolder, documentId.ToString("N"));
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
    }

    public string DataPath => _dbPath;
    public string AttachmentFolder => _attachmentFolder;
}
