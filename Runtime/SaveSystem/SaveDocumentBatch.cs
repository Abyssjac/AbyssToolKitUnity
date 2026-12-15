using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

/// <summary>Optional backend for applications that own a coordinated multi-document save.</summary>
public interface IGameSaveBackend
{
    void Save();
    void Load();
    void DeleteSave();
    bool SaveExists();
    string GetSavePath();
}

/// <summary>
/// A durable generation is installed by directory rename. Visible JSON files are mirrors;
/// interrupted mirror writes recover from the last complete committed generation.
/// Previous generation is retained, including its media references.
/// </summary>
public static class SaveDocumentBatch
{
    [Serializable] private sealed class Commit { public List<Entry> files = new List<Entry>(); }
    [Serializable] private sealed class Entry { public string name, sha256; }
    public static void Write(string root, IReadOnlyDictionary<string, string> documents)
    {
        Directory.CreateDirectory(root);
        string next = Path.Combine(root, ".save-next"), current = Path.Combine(root, ".save-current"), previous = Path.Combine(root, ".save-previous");
        if (Directory.Exists(next)) Directory.Delete(next, true);
        Directory.CreateDirectory(next);
        var commit = new Commit();
        foreach (var item in documents.OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            CheckName(item.Key);
            byte[] bytes = new UTF8Encoding(false).GetBytes(item.Value);
            using (var stream = new FileStream(Path.Combine(next, item.Key), FileMode.CreateNew, FileAccess.Write, FileShare.None))
            { stream.Write(bytes, 0, bytes.Length); stream.Flush(true); }
            commit.files.Add(new Entry { name = item.Key, sha256 = Hash(bytes) });
        }
        File.WriteAllText(Path.Combine(next, ".commit.json"), JsonUtility.ToJson(commit, true), new UTF8Encoding(false));
        if (Directory.Exists(current))
        {
            bool validCurrent = false;
            try { ReadFolder(current); validCurrent = true; } catch (Exception e) when (IsReadFailure(e)) { }
            if (validCurrent)
            {
                if (Directory.Exists(previous)) Directory.Delete(previous, true);
                Directory.Move(current, previous);
            }
            else Directory.Delete(current, true); // Retain a known-good previous generation after recovery.
        }
        Directory.Move(next, current);
        // The authoritative generation is now durable. A failed mirror must not undo it.
        try
        {
            foreach (var item in commit.files) File.Copy(Path.Combine(current, item.name), Path.Combine(root, item.name), true);
            File.Copy(Path.Combine(current, ".commit.json"), Path.Combine(root, ".commit.json"), true);
        }
        catch (IOException e) { Debug.LogWarning("[SaveDocumentBatch] Saved generation; visible mirror will recover on load: " + e.Message); }
    }
    public static Dictionary<string, string> Read(string root, out bool recovered)
    {
        recovered = false;
        int attempt = 0;
        foreach (string folder in new[] { Path.Combine(root, ".save-current"), root, Path.Combine(root, ".save-previous") })
        {
            try { var result = ReadFolder(folder); recovered = attempt > 0; return result; }
            catch (Exception e) when (IsReadFailure(e)) { attempt++; }
        }
        throw new InvalidDataException("No complete save generation found in " + root);
    }
    private static Dictionary<string, string> ReadFolder(string folder)
    {
        var commit = JsonUtility.FromJson<Commit>(File.ReadAllText(Path.Combine(folder, ".commit.json")));
        if (commit == null || commit.files == null || commit.files.Count == 0) throw new InvalidDataException("Empty commit.");
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in commit.files)
        {
            if (entry == null) throw new InvalidDataException("Empty commit entry.");
            CheckName(entry.name);
            byte[] bytes = File.ReadAllBytes(Path.Combine(folder, entry.name));
            if (Hash(bytes) != entry.sha256) throw new InvalidDataException("Checksum mismatch: " + entry.name);
            result.Add(entry.name, Encoding.UTF8.GetString(bytes));
        }
        return result;
    }
    private static bool IsReadFailure(Exception e) => e is IOException || e is InvalidDataException || e is ArgumentException || e is UnauthorizedAccessException;
    public static bool Exists(string root) => new[] { root, Path.Combine(root, ".save-current"), Path.Combine(root, ".save-previous") }
        .Any(path => File.Exists(Path.Combine(path, ".commit.json")));
    private static string Hash(byte[] bytes) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant(); }
    private static void CheckName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || Path.GetFileName(name) != name || !name.EndsWith(".json", StringComparison.Ordinal))
            throw new ArgumentException("Save documents must be plain .json filenames.");
    }
}
