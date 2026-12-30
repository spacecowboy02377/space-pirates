#if NATIVE_LEDGER
// Supplement RadioWatch/Lab.cs without changing its fail-closed storage stubs.
global using System;
global using System.Collections.Generic;
global using System.IO;
global using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace UnityEngine {
    public sealed class DefaultExecutionOrder : Attribute { public DefaultExecutionOrder(int priority) { } }
#if UNITY_5_3_OR_NEWER
    // This selects Unity's actual Codec and SoloSlot branches, not Unity's native JSON implementation.
    public static class JsonUtility {
        static readonly JsonSerializerOptions Fields = Options();
        static JsonSerializerOptions Options() {
            var resolver = new DefaultJsonTypeInfoResolver();
            resolver.Modifiers.Add(t => {
                for (int i = t.Properties.Count - 1; i >= 0; i--)
                    if (t.Properties[i].AttributeProvider?.IsDefined(typeof(NonSerializedAttribute), false) == true)
                        t.Properties.RemoveAt(i);
            });
            return new JsonSerializerOptions { IncludeFields = true, TypeInfoResolver = resolver };
        }
        public static string ToJson<T>(T value) => JsonSerializer.Serialize(value, Fields);
        public static T FromJson<T>(string text) {
            try { return JsonSerializer.Deserialize<T>(text, Fields); }
            catch (JsonException error) { throw new ArgumentException("Bad JSON", error); }
        }
    }
#endif
}

namespace Solar {
    // The native controller resolves these unqualified names in its own namespace first.
    internal static class Application {
        public static bool isFocused = true, runInBackground;
        public static int targetFrameRate, Reads;
        public static string Root;
        public static string persistentDataPath {
            get { Reads++; return Root ?? throw new InvalidOperationException("No test sandbox"); }
        }
    }
    internal static class Debug {
        public static Exception Last;
        public static void LogException(Exception error) => Last = error;
    }
    internal static class PlayerPrefs {
        public static readonly Dictionary<string, string> Values = new();
        public static int Reads, Writes;
        static bool Ledger(string key) => key.StartsWith("solar.flight.ledger.", StringComparison.Ordinal);
        public static string GetString(string key, string fallback = "") {
            if (Ledger(key)) Reads++;
            return Values.GetValueOrDefault(key, fallback);
        }
        public static bool HasKey(string key) {
            if (Ledger(key)) Reads++;
            return Values.ContainsKey(key);
        }
        public static void SetString(string key, string value) {
            if (Ledger(key)) Writes++;
            Values[key] = value;
        }
        public static int GetInt(string key, int fallback) => fallback;
        public static void SetInt(string key, int value) { }
    }
}
#endif
