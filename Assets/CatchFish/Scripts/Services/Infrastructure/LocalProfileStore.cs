using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;

/// <summary>Alternates two generations of one device profile, keeping the last commit intact during writes.</summary>
public sealed class LocalProfileStore
{
    private const int Version = 1;
    private readonly string _directory;
    private long _generation;

    public LocalProfileStore(string directory)
    {
        _directory = directory;
    }

    // Only missing files mean first launch. A locked file may hold newer progress, so propagate I/O errors.
    internal string Load()
    {
        Directory.CreateDirectory(_directory);
        var first = ReadSlot(0, out var firstExists);
        var second = ReadSlot(1, out var secondExists);
        var latest = (first?.Generation ?? 0) > (second?.Generation ?? 0) ? first : second;
        if (latest == null && (firstExists || secondExists))
        {
            throw new ApiException("save_corrupt", "Could not recover your local save. Your files have been kept.");
        }

        _generation = latest?.Generation ?? 0;
        return latest?.Profile;
    }

    internal void Save(string profile)
    {
        var next = checked(_generation + 1);
        var record = new Record
        {
            Version = Version,
            Generation = next,
            Profile = profile,
            Checksum = Checksum(next, profile),
        };
        var path = Slot(next % 2);
        var temporary = path + ".tmp";
        var bytes = Encoding.UTF8.GetBytes(Json.Serialize(record));
        using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true);
        }

        // Only the older slot is removed. An interrupted rename leaves the current slot readable.
        File.Delete(path);
        File.Move(temporary, path);
        _generation = next;
    }

    private string Slot(long index) => Path.Combine(_directory, $"profile-{index}.json");

    private Record ReadSlot(int index, out bool exists)
    {
        exists = true;
        try
        {
            var record = Json.Deserialize<Record>(File.ReadAllText(Slot(index)));
            if (record == null || record.Version <= 0)
            {
                return null;
            }

            if (record.Version > Version)
            {
                throw new ApiException("save_version", "Update the game to open this local save.");
            }

            if (record.Generation <= 0 || record.Generation % 2 != index || string.IsNullOrEmpty(record.Profile)
                || record.Checksum != Checksum(record.Generation, record.Profile))
            {
                return null;
            }

            var state = Json.Deserialize<GameState>(record.Profile);
            return state?.Player?.FishCollection != null && state.Quests?.Active != null && state.Quests.Completed != null
                && state.School?.Classes != null && state.Home != null && state.Daily != null
                && state.Equipment?.Owned != null && state.Equipment.Equipped != null && state.SavedAt != default
                ? record : null;
        }
        catch (FileNotFoundException)
        {
            exists = false;
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Checksum(long generation, string profile)
    {
        using (var hash = SHA256.Create())
        {
            var content = generation.ToString(CultureInfo.InvariantCulture) + ":" + profile;
            return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(content)));
        }
    }

    /// <summary>Checksummed payload with a format version independent of the bundled content version.</summary>
    private sealed class Record
    {
        public int Version { get; set; }
        public long Generation { get; set; }
        public string Profile { get; set; }
        public string Checksum { get; set; }
    }
}
