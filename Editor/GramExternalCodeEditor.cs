using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Unity.VisualStudio.Editor;
using Unity.CodeEditor;
using UnityEditor;
using UnityEngine;

#if UNITY_6000_5_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace UnityGram
{
    public partial class GramExternalCodeEditor : IExternalCodeEditor
    {
#if UNITY_6000_5_OR_NEWER
        [NoAutoStaticsCleanup]
#endif
        static readonly ILogger Logger = GramLogger.Create();

        [InitializeOnLoadMethod]
        static void Initialize()
        {
            CodeEditor.Register(new GramExternalCodeEditor());
        }

        string execPath;
        string projectPath;
        IGenerator generator;

        static IGenerator CreateSdkStyleGeneration()
        {
            var assembly = typeof(IGenerator).Assembly;
            var type = assembly.GetType("Microsoft.Unity.VisualStudio.Editor.SdkStyleProjectGeneration");
            return (IGenerator)Activator.CreateInstance(type);
        }

        #region IExternalCodeEditor Impl

        void IExternalCodeEditor.Initialize(string editorInstallationPath)
        {
            execPath = editorInstallationPath;
            projectPath = Directory.GetParent(Application.dataPath).FullName;

            generator = CreateSdkStyleGeneration();
        }

        void IExternalCodeEditor.SyncAll()
        {
            AddSettingsIfNeeded();
            generator.Sync();
        }

        void IExternalCodeEditor.SyncIfNeeded(string[] addedFiles, string[] deletedFiles, string[] movedFiles, string[] movedFromFiles, string[] importedFiles)
        {
            AddSettingsIfNeeded();
            generator.SyncIfNeeded(addedFiles.Union(deletedFiles).Union(movedFiles).Union(movedFromFiles), importedFiles);
        }

        CodeEditor.Installation[] IExternalCodeEditor.Installations => GetInstallations();

        bool IExternalCodeEditor.OpenProject(string filePath, int line, int column)
        {
            if (!string.IsNullOrEmpty(filePath) && !generator.IsSupportedFile(filePath))
            {
                Logger.Log($"File '{filePath}' is not supported by the generator.");
                return false;
            }

            AddSettingsIfNeeded();
            generator.Sync();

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
            List<CodeEditor.Installation> results = new();

            string[] paths = new string[]
            {
                // [Linux]
                "/usr/bin/gram",
                Path.Combine(Paths.Home, ".local", "bin", "gram"),

                // [Windows]
                Path.Combine(Paths.ProgramFiles, "Gram", "bin", "Gram.exe"),
                Path.Combine(Paths.ProgramFilesX86, "Gram", "bin", "Gram.exe"),
                Path.Combine(Paths.LocalAppData, "Programs", "Gram", "Gram.exe"), // common for user-level installs
                Path.Combine(Paths.LocalAppData, "Gram", "bin", "Gram.exe")
            };

            foreach (string path in paths)
            {
                if (!File.Exists(path)) continue;

                results.Add(new() { Name = "Gram", Path = path });
                break;
            }

            return results.ToArray();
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
            EditorGUILayout.LabelField("Generate .csproj files for:");
            EditorGUI.indentLevel++;
            SettingsButton(ProjectGenerationFlag.Embedded, "Embedded packages", "", generator);
            SettingsButton(ProjectGenerationFlag.Local, "Local packages", "", generator);
            SettingsButton(ProjectGenerationFlag.Registry, "Registry packages", "", generator);
            SettingsButton(ProjectGenerationFlag.Git, "Git packages", "", generator);
            SettingsButton(ProjectGenerationFlag.BuiltIn, "Built-in packages", "", generator);
            SettingsButton(ProjectGenerationFlag.LocalTarBall, "Local tarball", "", generator);
            SettingsButton(ProjectGenerationFlag.Unknown, "Packages from unknown sources", "", generator);
            SettingsButton(ProjectGenerationFlag.PlayerAssemblies, "Player projects", "For each player project generate an additional csproj with the name 'project-player.csproj'", generator);
            RegenerateProjectFiles(generator);
            EditorGUI.indentLevel--;
        }

        private static void RegenerateProjectFiles(IGenerator generator)
        {
            var rect = EditorGUI.IndentedRect(EditorGUILayout.GetControlRect());
            rect.width = 252;
            if (GUI.Button(rect, "Regenerate project files"))
            {
                generator.Sync();
            }
        }

        private static void SettingsButton(ProjectGenerationFlag preference, string guiMessage, string toolTip, IGenerator generator)
        {
            var prevValue = generator.AssemblyNameProvider.ProjectGenerationFlag.HasFlag(preference);

            var newValue = EditorGUILayout.Toggle(new GUIContent(guiMessage, toolTip), prevValue);
            if (newValue != prevValue)
                generator.AssemblyNameProvider.ToggleProjectGeneration(preference);
        }

        #endregion
    }
}
