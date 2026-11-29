using System;

namespace UnityGram
{
    internal static class Paths
    {
        public static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    
        public static string ProgramFiles => Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        public static string ProgramFilesX86 => Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        
        public static string LocalAppData => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    }
}
