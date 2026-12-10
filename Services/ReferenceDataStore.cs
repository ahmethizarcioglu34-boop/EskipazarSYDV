using Microsoft.Data.Sqlite;
using EskipazarWpfStarter.Models;

namespace EskipazarWpfStarter.Services;

/// <summary>Persists institution, personnel and letter-template directory records in the same local DB as documents.</summary>
public sealed class ReferenceDataStore
{
    private readonly string _dbPath;

    public ReferenceDataStore()
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "EskipazarSYDV", "WpfStarter");
        Directory.CreateDirectory(folder);
        _dbPath = Path.Combine(folder, "documents.db");
        EnsureSchema();
        SeedDefaultTemplates();
    }

    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection($"Data Source={_dbPath};Default Timeout=15");
        connection.Open();
        using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys=ON; PRAGMA busy_timeout=15000;";
        pragma.ExecuteNonQuery();
        return connection;
    }

    private void EnsureSchema()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = @"
CREATE TABLE IF NOT EXISTS ReferenceRecords (
    Id TEXT PRIMARY KEY,
    EntityType TEXT NOT NULL,
    Name TEXT NOT NULL,
    Category TEXT NOT NULL DEFAULT '',
    Info1 TEXT NOT NULL DEFAULT '',
    Info2 TEXT NOT NULL DEFAULT '',
    Info3 TEXT NOT NULL DEFAULT '',
    Info4 TEXT NOT NULL DEFAULT '',
    Info5 TEXT NOT NULL DEFAULT '',
    Option1 INTEGER NOT NULL DEFAULT 0,
    Option2 INTEGER NOT NULL DEFAULT 0,
    IsActive INTEGER NOT NULL DEFAULT 1,
    CreatedAt TEXT NOT NULL,
    UpdatedAt TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS IX_ReferenceRecords_Type_Name
    ON ReferenceRecords(EntityType, Name COLLATE NOCASE);
CREATE INDEX IF NOT EXISTS IX_ReferenceRecords_Type_Active
    ON ReferenceRecords(EntityType, IsActive);";
        command.ExecuteNonQuery();
    }

    private void SeedDefaultTemplates()
    {
        if (Count(ReferenceEntityType.LetterTemplate, includeInactive: true) > 0) return;

        var templates = new[]
        {
            new ReferenceEntity
            {
                EntityType = ReferenceEntityType.LetterTemplate,
                Name = "Üst Yazı", Category = "Genel", Info1 = "Kurum içi ve kurumlar arası resmî üst yazı taslağı",
                Info2 = "{{Subject}}", Info3 = "{{Recipient}}\n\nİlgi: {{ReferenceText}}\n\n{{BodyText}}\n\nBilgilerinize arz ederim.",
                Info4 = "Ekler: {{Attachments}}\nDağıtım: {{Distribution}}"
            },
            new ReferenceEntity
            {
                EntityType = ReferenceEntityType.LetterTemplate,
                Name = "Bilgi Talep Yazısı", Category = "Bilgi Talebi", Info1 = "Bir kurumdan bilgi veya belge istemek için taslak",
                Info2 = "Bilgi ve belge talebi", Info3 = "{{Recipient}}\n\nKurumumuzun görev alanına giren {{Subject}} hakkında gerekli bilgi ve belgelerin gönderilmesi hususunda;\n\nBilgilerinizi ve gereğini arz ederim.",
                Info4 = "Ekler: {{Attachments}}"
            },
            new ReferenceEntity
            {
                EntityType = ReferenceEntityType.LetterTemplate,
                Name = "Cevap Yazısı", Category = "Cevap", Info1 = "Gelen evraka cevap vermek için taslak",
                Info2 = "İlgi yazınıza cevap", Info3 = "{{Recipient}}\n\nİlgi: {{IncomingDate}} tarihli ve {{IncomingNumber}} sayılı yazınız.\n\n{{BodyText}}\n\nBilgilerinize arz ederim.",
                Info4 = ""
            },
            new ReferenceEntity
            {
                EntityType = ReferenceEntityType.LetterTemplate,
                Name = "Olur Yazısı", Category = "Onay", Info1 = "Makam değerlendirmesine sunulacak olur taslağı",
                Info2 = "Olur", Info3 = "MAKAMINIZA\n\n{{Subject}} konusunun değerlendirilerek uygun görülmesi halinde olurlarınıza arz ederim.\n\n{{PreparedBy}}\n{{PreparedByTitle}}\n\nOLUR\n{{SignatoryName}}\n{{SignatoryTitle}}",
                Info4 = ""
            }
        };

        foreach (var template in templates) Save(template);
    }

    public int Count(ReferenceEntityType type, bool includeInactive = false)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM ReferenceRecords WHERE EntityType=$type" + (includeInactive ? ";" : " AND IsActive=1;");
        command.Parameters.AddWithValue("$type", type.ToString());
        return Convert.ToInt32(command.ExecuteScalar());
    }

    public List<ReferenceEntity> Load(ReferenceEntityType type, string search = "", bool includeInactive = false)
    {
        var result = new List<ReferenceEntity>();
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = @"SELECT Id, EntityType, Name, Category, Info1, Info2, Info3, Info4, Info5,
Option1, Option2, IsActive, CreatedAt, UpdatedAt
FROM ReferenceRecords
WHERE EntityType=$type
AND ($includeInactive=1 OR IsActive=1)
AND ($search='' OR Name LIKE $like OR Category LIKE $like OR Info1 LIKE $like OR Info2 LIKE $like OR Info3 LIKE $like OR Info4 LIKE $like OR Info5 LIKE $like)
ORDER BY IsActive DESC, Name COLLATE NOCASE;";
        command.Parameters.AddWithValue("$type", type.ToString());
        command.Parameters.AddWithValue("$includeInactive", includeInactive ? 1 : 0);
        command.Parameters.AddWithValue("$search", search.Trim());
        command.Parameters.AddWithValue("$like", $"%{search.Trim()}%");
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new ReferenceEntity
            {
                Id = Guid.Parse(reader.GetString(0)),
                EntityType = Enum.Parse<ReferenceEntityType>(reader.GetString(1)),
                Name = reader.GetString(2), Category = reader.GetString(3),
                Info1 = reader.GetString(4), Info2 = reader.GetString(5), Info3 = reader.GetString(6),
                Info4 = reader.GetString(7), Info5 = reader.GetString(8),
                Option1 = reader.GetInt64(9) != 0, Option2 = reader.GetInt64(10) != 0,
                IsActive = reader.GetInt64(11) != 0,
                CreatedAt = DateTime.Parse(reader.GetString(12)), UpdatedAt = DateTime.Parse(reader.GetString(13))
            });
        }
        return result;
    }

    public void Save(ReferenceEntity entity)
    {
        if (string.IsNullOrWhiteSpace(entity.Name))
            throw new InvalidOperationException("Ad alanı boş bırakılamaz.");

        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        using (var duplicate = connection.CreateCommand())
        {
            duplicate.Transaction = transaction;
            duplicate.CommandText = @"SELECT COUNT(*) FROM ReferenceRecords
WHERE EntityType=$type AND Name=$name COLLATE NOCASE AND Id<>$id AND IsActive=1;";
            duplicate.Parameters.AddWithValue("$type", entity.EntityType.ToString());
            duplicate.Parameters.AddWithValue("$name", entity.Name.Trim());
            duplicate.Parameters.AddWithValue("$id", entity.Id.ToString());
            if (Convert.ToInt32(duplicate.ExecuteScalar()) > 0)
                throw new InvalidOperationException("Aynı adla aktif bir kayıt zaten bulunuyor.");
        }

        entity.Name = entity.Name.Trim();
        entity.UpdatedAt = DateTime.Now;
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"INSERT INTO ReferenceRecords
(Id,EntityType,Name,Category,Info1,Info2,Info3,Info4,Info5,Option1,Option2,IsActive,CreatedAt,UpdatedAt)
VALUES($id,$type,$name,$category,$info1,$info2,$info3,$info4,$info5,$option1,$option2,$active,$created,$updated)
ON CONFLICT(Id) DO UPDATE SET
Name=excluded.Name, Category=excluded.Category, Info1=excluded.Info1, Info2=excluded.Info2,
Info3=excluded.Info3, Info4=excluded.Info4, Info5=excluded.Info5, Option1=excluded.Option1,
Option2=excluded.Option2, IsActive=excluded.IsActive, UpdatedAt=excluded.UpdatedAt;";
        command.Parameters.AddWithValue("$id", entity.Id.ToString());
        command.Parameters.AddWithValue("$type", entity.EntityType.ToString());
        command.Parameters.AddWithValue("$name", entity.Name);
        command.Parameters.AddWithValue("$category", entity.Category ?? "");
        command.Parameters.AddWithValue("$info1", entity.Info1 ?? "");
        command.Parameters.AddWithValue("$info2", entity.Info2 ?? "");
        command.Parameters.AddWithValue("$info3", entity.Info3 ?? "");
        command.Parameters.AddWithValue("$info4", entity.Info4 ?? "");
        command.Parameters.AddWithValue("$info5", entity.Info5 ?? "");
        command.Parameters.AddWithValue("$option1", entity.Option1 ? 1 : 0);
        command.Parameters.AddWithValue("$option2", entity.Option2 ? 1 : 0);
        command.Parameters.AddWithValue("$active", entity.IsActive ? 1 : 0);
        command.Parameters.AddWithValue("$created", entity.CreatedAt.ToString("O"));
        command.Parameters.AddWithValue("$updated", entity.UpdatedAt.ToString("O"));
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    public void SetActive(Guid id, bool isActive)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE ReferenceRecords SET IsActive=$active, UpdatedAt=$updated WHERE Id=$id;";
        command.Parameters.AddWithValue("$active", isActive ? 1 : 0);
        command.Parameters.AddWithValue("$updated", DateTime.Now.ToString("O"));
        command.Parameters.AddWithValue("$id", id.ToString());
        if (command.ExecuteNonQuery() == 0)
            throw new InvalidOperationException("Kayıt bulunamadı veya daha önce kaldırılmış.");
    }
}
