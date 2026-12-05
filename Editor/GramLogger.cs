using System;
using System.IO;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace UnityGram
{
    internal class GramLogger
    {
        public static ILogger Create([CallerFilePath] string filePath = null)
        {
            var path = filePath;
            var tag = Path.GetFileNameWithoutExtension(path);

#if UNITY_GRAM_DEBUG
            var handler = new LogHandler(tag, Debug.unityLogger.logHandler);
#else
            var handler = new LogHandler(tag, null);
#endif

            return new Logger(handler);
        }

        private class LogHandler : ILogHandler
        {
            private readonly ILogHandler logHandler;
            private readonly string tag;

            public LogHandler(string tag, ILogHandler logHandler = null)
            {
                this.tag = tag;
                this.logHandler = logHandler;
            }

            public void LogException(Exception exception, UnityEngine.Object context)
                => logHandler?.LogException(exception, context);

            public void LogFormat(LogType logType, UnityEngine.Object context, string format, params object[] args)
                => logHandler?.LogFormat(logType, context, $"[{tag}] {format}", args);
        }
    }
}
