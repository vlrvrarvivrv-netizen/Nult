using System;
using System.IO;

class StorageTest {
    static void Main() {
        string dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try {
            string legacy = Path.Combine(dir, "chat.json");
            string file = Path.Combine(dir, "chats-v2.json");
            File.WriteAllText(legacy, "original");
            ChatStorage.Save(file, "one");
            ChatStorage.Save(file, "two");
            ChatStorage.Save(file, "three");
            if (File.ReadAllText(legacy) != "original" ||
                File.ReadAllText(legacy + ".bak") != "original" ||
                File.ReadAllText(file + ".bak") != "two" ||
                File.ReadAllText(file) != "three") throw new Exception("History mismatch");
        } finally {
            Directory.Delete(dir, true);
        }
    }
}
