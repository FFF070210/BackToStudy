using System;
using System.IO;
using System.Text;
using System.Threading;

namespace ReviewDesk
{
    internal static class Bridge
    {
        private const string Manifest = @"{
  ""$schema"": ""https://agent-plugins.org/schemas/1.1.0/plugin.schema.json"",
  ""name"": ""back-to-study-v3"",
  ""version"": ""3.0.0"",
  ""displayName"": ""回到这题"",
  ""description"": ""仅在本机传递会话编号及发送、完成事件。不会保存对话正文。""
}
";

        private const string Hooks = @"{
  ""$schema"": ""https://agent-plugins.org/schemas/1.1.0/hooks.schema.json"",
  ""hooks"": {
    ""UserPromptSubmit"": [{ ""command"": ""./scripts/StudyHook.exe"", ""args"": [""submit""] }],
    ""Stop"": [{ ""command"": ""./scripts/StudyHook.exe"", ""args"": [""stop""] }]
  }
}
";

        // Install the manifest last, remove it first. Never run an installer or a shell.
        private static readonly string[] Files = { @"scripts\StudyHook.exe", "hooks.json", "plugin.json" };

        private static byte[][] Package()
        {
            using (Stream input = typeof(Bridge).Assembly.GetManifestResourceStream("StudyHook.exe"))
            using (var memory = new MemoryStream())
            {
                if (input == null) throw new IOException("程序缺少联动组件，请使用完整版本。");
                input.CopyTo(memory);
                return new[] { memory.ToArray(), Encoding.UTF8.GetBytes(Hooks.Replace("\r", "")),
                    Encoding.UTF8.GetBytes(Manifest.Replace("\r", "")) };
            }
        }

        // Do not follow a junction or a symbolic link inside the selected workspace.
        private static bool ExistingDirectory(string path)
        {
            FileAttributes attr;
            try { attr = File.GetAttributes(path); }
            catch (FileNotFoundException) { return false; }
            catch (DirectoryNotFoundException) { return false; }
            if ((attr & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != FileAttributes.Directory)
                throw new IOException("插件路径含有链接或同名文件，操作已取消。");
            return true;
        }

        private static string PluginDirectory(string workspace, bool createParents)
        {
            if (String.IsNullOrWhiteSpace(workspace) || workspace.Length < 3 ||
                !Char.IsLetter(workspace[0]) || workspace[1] != ':' ||
                (workspace[2] != '\\' && workspace[2] != '/'))
                throw new IOException("请先选择本机复习项目的根目录。");
            string path = Path.GetFullPath(workspace);
            if (new DriveInfo(path.Substring(0, 3)).DriveType == DriveType.Network ||
                !ExistingDirectory(path))
                throw new IOException("请选择已存在的本机复习项目文件夹。");
            foreach (string name in new[] { ".agents", "plugins" })
            {
                path = Path.Combine(path, name);
                if (!ExistingDirectory(path) && createParents)
                {
                    Directory.CreateDirectory(path);
                    if (!ExistingDirectory(path)) throw new IOException("插件目录不可用。");
                }
            }
            return Path.Combine(path, "back-to-study-v3");
        }

        private static bool SameFile(string path, byte[] expected)
        {
            var file = new FileInfo(path);
            if (!file.Exists || (file.Attributes & FileAttributes.ReparsePoint) != 0 ||
                file.Length != expected.Length) return false;
            using (var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                for (int i = 0; i < expected.Length; i++)
                    if (input.ReadByte() != expected[i]) return false;
                return input.ReadByte() < 0;
            }
        }

        private static bool SamePackage(string root, byte[][] data)
        {
            if (!ExistingDirectory(Path.Combine(root, "scripts"))) return false;
            for (int i = 0; i < Files.Length; i++)
                if (!SameFile(Path.Combine(root, Files[i]), data[i])) return false;
            return true;
        }

        private static void RemoveEmptyDirectory(string path)
        {
            if (ExistingDirectory(path) && Directory.GetFileSystemEntries(path).Length == 0)
                Directory.Delete(path, false);
        }

        internal static string Install(string workspace)
        {
            try
            {
                byte[][] data = Package();
                string root = PluginDirectory(workspace, true);
                if (ExistingDirectory(root))
                    return SamePackage(root, data)
                        ? "该项目已安装联动。请在 Antigravity 中重新打开项目并新建对话。"
                        : "已有同名插件目录或版本不同。未覆盖任何文件。";

                string scripts = Path.Combine(root, "scripts");
                Directory.CreateDirectory(root);
                if (!ExistingDirectory(root)) throw new IOException("插件目录不可用。");
                Directory.CreateDirectory(scripts);
                if (!ExistingDirectory(scripts)) throw new IOException("插件脚本目录不可用。");
                int written = 0;
                try
                {
                    for (; written < Files.Length; written++)
                    {
                        using (var output = new FileStream(Path.Combine(root, Files[written]),
                            FileMode.CreateNew, FileAccess.Write, FileShare.None))
                            output.Write(data[written], 0, data[written].Length);
                    }
                }
                catch
                {
                    // Only roll back files this call created and whose contents still match.
                    if (ExistingDirectory(root) && ExistingDirectory(scripts))
                    {
                        while (--written >= 0)
                        {
                            string file = Path.Combine(root, Files[written]);
                            if (SameFile(file, data[written])) File.Delete(file);
                        }
                        RemoveEmptyDirectory(scripts);
                        RemoveEmptyDirectory(root);
                    }
                    throw;
                }
                return "联动已装到所选项目。请在 Antigravity 中重新打开项目并新建对话。";
            }
            catch (Exception e) { return "安装未完成。" + e.Message; }
        }

        internal static string Remove(string workspace)
        {
            try
            {
                string root = PluginDirectory(workspace, false);
                if (!ExistingDirectory(root)) return "该项目里没有找到联动插件。";
                byte[][] data = Package();
                if (!SamePackage(root, data))
                    return "插件文件有改动、缺失或版本不同，已保留原文件。";
                for (int i = Files.Length - 1; i >= 0; i--)
                {
                    string file = Path.Combine(root, Files[i]);
                    if (!ExistingDirectory(root) || !ExistingDirectory(Path.Combine(root, "scripts")) ||
                        !SameFile(file, data[i]))
                        throw new IOException("发现文件变化，已停止移除。");
                    File.Delete(file);
                }
                RemoveEmptyDirectory(Path.Combine(root, "scripts"));
                RemoveEmptyDirectory(root);
                return "已移除本项目的联动。请在 Antigravity 中重新打开项目。";
            }
            catch (Exception e) { return "移除未完成。" + e.Message; }
        }
    }
}


