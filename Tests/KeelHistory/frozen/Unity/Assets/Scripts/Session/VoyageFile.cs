using System;
using System.IO;
using System.Text;
using System.Threading;

namespace Solar {
    /// <summary>Storage only: the caller chooses the solo slot and validates its payload.</summary>
    public static class VoyageFile {
        // The current ledger is only a few hundred bytes. Don't allocate a corrupt file's full length.
        const int MaxBytes = 1024 * 1024;
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(true, true);

        static bool Accept(string payload, Func<string, bool> valid) {
            if (valid == null || string.IsNullOrWhiteSpace(payload)) return false;
            try { return Utf8.GetByteCount(payload) <= MaxBytes && valid(payload); }
            catch (ArgumentException) { return false; } // JsonUtility
            catch (FormatException) { return false; }
            catch (OverflowException) { return false; }
            catch (InvalidDataException) { return false; }
#if NET5_0_OR_GREATER
            catch (System.Text.Json.JsonException) { return false; } // Flight Test
#endif
        }

        static string Read(string path, Func<string, bool> valid) {
            try {
                using var file = File.OpenRead(path);
                if (file.Length > MaxBytes) return null;
                // Consume an optional UTF-8 BOM without switching to a replacement-character decoder.
                using var reader = new StreamReader(file, Utf8, false);
                string text = reader.ReadToEnd();
                return Accept(text, valid) ? text : null;
            } catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
            catch (DecoderFallbackException) { return null; }
        }

        static bool StorageError(Exception e) => e is IOException or UnauthorizedAccessException or NotSupportedException;

        // Serialize inspection, rotation and repair across both clients, even in separate processes.
        static bool Transaction(Func<bool> operation) {
            try {
                using var gate = new Mutex(false, "Solar.Cutthroats.VoyageFile");
                try { if (!gate.WaitOne(2000)) return false; }
                catch (AbandonedMutexException) { /* We own it now; revalidate on disk. */ }
                try { return operation(); }
                finally { gate.ReleaseMutex(); }
            } catch (Exception e) when (StorageError(e)) { return false; }
        }

        static void Publish(string path, string payload, string backup) {
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            byte[] bytes = Utf8.GetBytes(payload);
            var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            try {
                using (file) {
                    file.Write(bytes, 0, bytes.Length);
                    file.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temp, path, backup);
                else File.Move(temp, path);
            } catch {
                File.Delete(temp);
                throw;
            }
        }

        /// <summary>Recovered means the returned text came from the backup, never an uncommitted temp.</summary>
        public static bool TryRead(string path, Func<string, bool> valid, out string payload, out bool recovered) {
            string text = null;
            bool fromBackup = false;
            bool ok = Transaction(() => {
                path = Path.GetFullPath(path);
                bool canRepair = true;
                try { text = Read(path, valid); }
                catch (Exception e) when (StorageError(e)) { canRepair = false; }
                if (text != null) return true;
                text = Read(path + ".bak", valid);
                if (text == null) return false;
                fromBackup = true;
                if (canRepair) Publish(path, text, null);
                return true;
            });
            payload = text;
            recovered = fromBackup;
            return ok || fromBackup; // Read-only directory: the backup can still be used.
        }

        public static bool TryCommit(string path, string payload, Func<string, bool> valid) {
            if (!Accept(payload, valid)) return false;
            return Transaction(() => {
                path = Path.GetFullPath(path);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string current = Read(path, valid);
                string backup = path + ".bak";
                bool seed = (current == null || current == payload) && Read(backup, valid) == null;
                if (current != payload) Publish(path, payload, current == null ? null : backup);
                if (seed) Publish(backup, payload, null);
                return true;
            });
        }
    }
}
