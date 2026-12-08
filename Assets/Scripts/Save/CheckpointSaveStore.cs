using System;
using System.IO;
using UnityEngine;

public static class CheckpointSaveStore
{
    [Serializable]
    public sealed class Record
    {
        public int version = 1;
        public string scenePath;
        public string entryId;
        public bool cleared;
    }

    // Internal storage injection keeps automated tests away from the player's real save.
    internal static string StoragePathOverride { get; set; }
    public static string SavePath => StoragePathOverride ?? Path.Combine(Application.persistentDataPath, "coffin-checkpoint.json");
    // Menu consumes this once when loading a shell. Direct gameplay starts fresh.
    public static Record PendingStart { get; set; }

    private static bool Valid(Record record)
    {
        return record != null && record.version == 1 && !string.IsNullOrWhiteSpace(record.scenePath) &&
            record.scenePath.StartsWith("Assets/", StringComparison.Ordinal) && record.scenePath.EndsWith(".unity", StringComparison.Ordinal) &&
            !string.IsNullOrWhiteSpace(record.entryId);
    }

    public static bool TryRead(out Record record, out string error, string path = null)
    {
        path = path ?? SavePath;
        record = null;
        error = null;
        foreach (string candidate in new[] { path, path + ".bak" })
        {
            try
            {
                if (!File.Exists(candidate)) continue;
                var value = JsonUtility.FromJson<Record>(File.ReadAllText(candidate));
                if (value != null && value.version == 1 && value.cleared) { error = null; return false; }
                if (!Valid(value) || (Application.isPlaying && !Application.CanStreamedLevelBeLoaded(value.scenePath)))
                    throw new InvalidDataException("Checkpoint version, room or entry is invalid.");
                record = value;
                if (candidate != path) error = "Recovered checkpoint from backup.";
                return true;
            }
            catch (Exception e) { error = "Cannot read checkpoint: " + e.Message; }
        }
        return false;
    }

    public static bool TryWrite(Record record, out string error, string path = null)
    {
        error = null;
        if (!Valid(record) && (record == null || record.version != 1 || !record.cleared))
        { error = "Invalid checkpoint data."; return false; }
        path = path ?? SavePath;
        string staging = path + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var stream = new FileStream(staging, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream))
            {
                writer.Write(JsonUtility.ToJson(record, true));
                writer.Flush();
                stream.Flush(true);
            }
            if (File.Exists(path)) File.Replace(staging, path, path + ".bak");
            else File.Move(staging, path);
            return true;
        }
        catch (Exception e) { error = "Checkpoint not saved: " + e.Message; return false; }
        finally { try { if (File.Exists(staging)) File.Delete(staging); } catch (IOException) { } }
    }

    public static bool TryClear(out string error, string path = null)
    {
        return TryWrite(new Record { cleared = true }, out error, path);
    }
}
