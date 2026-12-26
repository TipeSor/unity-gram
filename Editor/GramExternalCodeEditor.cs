using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Unity.CodeEditor;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace UnityGram
{
    public partial class GramExternalCodeEditor : IExternalCodeEditor
    {
        [NoAutoStaticsCleanup]
        static readonly ILogger Logger = GramLogger.Create();

        [InitializeOnLoadMethod]
        static void Initialize()
        {
            CodeEditor.Register(new GramExternalCodeEditor());
        }

        string execPath;
        string projectPath;
        static bool IsSupportedFile(string filePath)
        {
            var extension = Path.GetExtension(filePath).TrimStart('.');
            return extension.Equals("dll", StringComparison.OrdinalIgnoreCase)
                || extension.Equals("asmdef", StringComparison.OrdinalIgnoreCase)
                || extension.Equals("additionalfile", StringComparison.OrdinalIgnoreCase)
                || EditorSettings.projectGenerationBuiltinExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase)
                || EditorSettings.projectGenerationUserExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
        }

        #region IExternalCodeEditor Impl

        void IExternalCodeEditor.Initialize(string editorInstallationPath)
        {
            execPath = editorInstallationPath;
            projectPath = Directory.GetParent(Application.dataPath).FullName;
        }

        void IExternalCodeEditor.SyncAll()
        {
            AddSettingsIfNeeded();
        }

        void IExternalCodeEditor.SyncIfNeeded(string[] addedFiles, string[] deletedFiles, string[] movedFiles, string[] movedFromFiles, string[] importedFiles)
        {
            AddSettingsIfNeeded();
        }

        CodeEditor.Installation[] IExternalCodeEditor.Installations => GetInstallations();

        bool IExternalCodeEditor.OpenProject(string filePath, int line, int column)
        {
            if (!string.IsNullOrEmpty(filePath) && !IsSupportedFile(filePath))
            {
                Logger.Log($"File '{filePath}' is not supported.");
                return false;
            }

            AddSettingsIfNeeded();

            var args = new StringBuilder($"\"{projectPath}\" ");

            if (!string.IsNullOrEmpty(filePath))
            {
                string fileArg = filePath;
                if (line >= 0)
                {
                    fileArg += $":{line}";
                    if (column >= 0) fileArg += $":{column}";
                }
                args.Append($"\"{fileArg}\"");
            }

            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = execPath,
                    Arguments = args.ToString(),
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                using (Process.Start(startInfo))
                {
                }

                return true;
            }
            catch (Exception ex)
            {
                Logger.Log($"Failed to start: {ex.Message}");
                return false;
            }
        }

        #endregion

        #region Discovery

        CodeEditor.Installation[] GetInstallations()
        {
            List<CodeEditor.Installation> results = [];

            string[] paths =
            [
                // [Linux]
                "/usr/bin/gram",
                Path.Combine(Paths.Home, ".local", "bin", "gram"),

                // [Windows]
                Path.Combine(Paths.ProgramFiles, "Gram", "bin", "Gram.exe"),
                Path.Combine(Paths.ProgramFilesX86, "Gram", "bin", "Gram.exe"),
                Path.Combine(Paths.LocalAppData, "Programs", "Gram", "Gram.exe"), // common for user-level installs
                Path.Combine(Paths.LocalAppData, "Gram", "bin", "Gram.exe")
            ];

            foreach (string path in paths)
            {
                if (!File.Exists(path)) continue;

                results.Add(new() { Name = "Gram", Path = path });
                break;
            }

            return [.. results];
        }

        bool IExternalCodeEditor.TryGetInstallationForPath(string editorPath, out CodeEditor.Installation installation)
        {
            foreach (var installed in GetInstallations())
            {
                if (installed.Path == editorPath)
                {
                    installation = installed;
                    return true;
                }
            }

            installation = default;
            return false;
        }

        #endregion

        #region Settings

        public void AddSettingsIfNeeded()
        {
            string settingsPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, ".gram", "settings.jsonc");
            if (!File.Exists(settingsPath))
            {
                Logger.Log("settings file not found, creating default settings file.");
                Directory.CreateDirectory(Path.GetDirectoryName(settingsPath));
                File.WriteAllText(settingsPath, GetDefaultSettings());
                return;
            }
        }

        static string GetDefaultSettings()
        {
            var exclusions = new[]
            {
                "**/.git",
                "**/.svn",
                "**/.hg",
                "**/.jj",
                "**/CVS",
                "**/.DS_Store",
                "**/Thumbs.db",
                "**/.classpath",
                "**/.settings",
                "**/.*",
                "**/*~",
                "**/*.meta",
                "**/*.booproj",
                "**/*.pibd",
                "**/*.suo",
                "**/*.user",
                "**/*.userprefs",
                "**/*.unityproj",
                "**/*.dll",
                "**/*.exe",
                "**/*.pdf",
                "**/*.mid",
                "**/*.midi",
                "**/*.wav",
                "**/*.gif",
                "**/*.ico",
                "**/*.jpg",
                "**/*.jpeg",
                "**/*.png",
                "**/*.psd",
                "**/*.tga",
                "**/*.tif",
                "**/*.tiff",
                "**/*.3ds",
                "**/*.3DS",
                "**/*.fbx",
                "**/*.FBX",
                "**/*.lxo",
                "**/*.LXO",
                "**/*.ma",
                "**/*.MA",
                "**/*.obj",
                "**/*.OBJ",
                "**/*.asset",
                "**/*.cubemap",
                "**/*.flare",
                "**/*.mat",
                "**/*.prefab",
                "**/*.unity",
                "build/",
                "Build/",
                "library/",
                "Library/",
                "obj/",
                "Obj/",
                "ProjectSettings/",
                "UserSettings/",
                "temp/",
                "Temp/",
                "logs",
                "Logs"
            };

            var builder = new StringBuilder();
            builder.AppendLine("{");
            builder.AppendLine("  \"file_scan_exclusions\": [");

            for (var i = 0; i < exclusions.Length; i++)
            {
                var suffix = i == exclusions.Length - 1 ? string.Empty : ",";
                builder.AppendLine($"    \"{exclusions[i]}\"{suffix}");
            }

            builder.AppendLine("  ]");
            builder.Append('}');
            return builder.ToString();
        }

        #endregion

        #region Preference GUI

        public void OnGUI()
        {
            EditorGUILayout.LabelField("Unity's MSBuild pipeline generates project files.");
        }

        #endregion
    }
}
