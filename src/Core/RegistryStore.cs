using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace TamilDivineName.Paratext95
{
    /// <summary>Reads and writes registry files. No registry logic lives here.</summary>
    public static class RegistryStore
    {
        private static JavaScriptSerializer NewSerializer()
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            serializer.RecursionLimit = 100;
            return serializer;
        }

        public static string GetRegistryPath(string projectShortName)
        {
            string baseDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TamilDivineName",
                "registries");

            return Path.Combine(baseDir, Sanitize(projectShortName) + ".json");
        }

        public static DivineNameRegistry Load(string projectShortName)
        {
            return LoadFrom(GetRegistryPath(projectShortName), projectShortName);
        }

        public static void Save(DivineNameRegistry registry)
        {
            SaveTo(registry, GetRegistryPath(registry.ProjectShortName));
        }

        public static DivineNameRegistry LoadFrom(string path, string projectShortName)
        {
            if (!File.Exists(path))
            {
                DivineNameRegistry fresh = new DivineNameRegistry();
                fresh.ProjectShortName = projectShortName;
                fresh.UpdatedUtc = DateTime.UtcNow;
                return fresh;
            }

            DivineNameRegistry registry;
            try
            {
                registry = NewSerializer().Deserialize<DivineNameRegistry>(File.ReadAllText(path, Encoding.UTF8));
            }
            catch (Exception ex)
            {
                throw new InvalidDataException(
                    "The registry file could not be read and has been left untouched:\r\n" + path +
                    "\r\nA previous copy may exist next to it with the extension .bak.\r\n" + ex.Message, ex);
            }

            if (registry == null)
                throw new InvalidDataException("The registry file is empty: " + path);

            if (string.IsNullOrEmpty(registry.ProjectShortName))
                registry.ProjectShortName = projectShortName;

            RegistryUpdater.Upgrade(registry);
            return registry;
        }

        /// <summary>
        /// Write the registry without ever leaving a half-written file: the new
        /// content goes to a temporary file first and the previous version is
        /// kept as a .bak copy.
        /// </summary>
        public static void SaveTo(DivineNameRegistry registry, string path)
        {
            if (registry == null) throw new ArgumentNullException("registry");

            registry.UpdatedUtc = DateTime.UtcNow;
            registry.SchemaVersion = DivineNameRegistry.CurrentSchemaVersion;

            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            string json = PrettyJson(NewSerializer().Serialize(registry));
            string temp = path + ".tmp";
            File.WriteAllText(temp, json, new UTF8Encoding(false));

            if (File.Exists(path))
                File.Replace(temp, path, path + ".bak");
            else
                File.Move(temp, path);
        }

        private static string Sanitize(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "unknown-project";
            foreach (char c in Path.GetInvalidFileNameChars())
                s = s.Replace(c, '_');
            return s;
        }

        /// <summary>
        /// Indent JSON for inspection. Only white space outside string literals
        /// is added, so the data itself can never be altered.
        /// </summary>
        public static string PrettyJson(string json)
        {
            StringBuilder sb = new StringBuilder(json.Length + json.Length / 4);
            int depth = 0;
            bool inString = false;

            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i];

                if (inString)
                {
                    sb.Append(c);
                    if (c == '\\' && i + 1 < json.Length)
                    {
                        i++;
                        sb.Append(json[i]);
                    }
                    else if (c == '"')
                    {
                        inString = false;
                    }
                    continue;
                }

                switch (c)
                {
                    case '"':
                        inString = true;
                        sb.Append(c);
                        break;
                    case '{':
                    case '[':
                        sb.Append(c);
                        if (i + 1 < json.Length && (json[i + 1] == '}' || json[i + 1] == ']'))
                        {
                            i++;
                            sb.Append(json[i]);
                        }
                        else
                        {
                            depth++;
                            NewLine(sb, depth);
                        }
                        break;
                    case '}':
                    case ']':
                        depth--;
                        NewLine(sb, depth);
                        sb.Append(c);
                        break;
                    case ',':
                        sb.Append(c);
                        NewLine(sb, depth);
                        break;
                    case ':':
                        sb.Append(": ");
                        break;
                    default:
                        if (!char.IsWhiteSpace(c)) sb.Append(c);
                        break;
                }
            }

            return sb.ToString();
        }

        private static void NewLine(StringBuilder sb, int depth)
        {
            sb.Append("\r\n");
            sb.Append(' ', Math.Max(depth, 0) * 2);
        }
    }
}
