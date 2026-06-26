using System;
using UnityEngine;

namespace ModFirstAid.Plugin.capture
{
    public class UnityExceptionLogHandler : ILogHandler
    {


        private readonly ILogHandler _inner;

        public UnityExceptionLogHandler(ILogHandler inner) => _inner = inner;

        public void LogException(Exception exception, UnityEngine.Object context)
        {
            GlobalTracker.OnMethodExceptionOccured(exception);
            _inner.LogException(exception, context);
        }

        public void LogFormat(LogType logType, UnityEngine.Object context, string format, params object[] args)
            => _inner.LogFormat(logType, context, format, args);
    }
}
