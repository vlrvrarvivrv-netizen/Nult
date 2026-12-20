using System;
using System.IO;

internal static class ChatStorage {
    public static void Save(string history, string text) {
        string legacy = Path.Combine(Path.GetDirectoryName(history), "chat.json");
        string temp = history + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try {
            File.WriteAllText(temp, text);
            if (File.Exists(history)) {
                File.Replace(temp, history, history + ".bak");
            } else {
                if (File.Exists(legacy) && !File.Exists(legacy + ".bak"))
                    File.Copy(legacy, legacy + ".bak");
                File.Move(temp, history);
            }
        } finally {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}
