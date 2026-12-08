using NuciLog.Core;

namespace NuciAPI.Middleware.Logging
{
    internal sealed class MyLogInfoKey : LogInfoKey
    {
        MyLogInfoKey(string name) : base(name) { }

        MyLogInfoKey(string name, bool isSensitive) : base(name, isSensitive) { }

        internal static LogInfoKey Accept => new MyLogInfoKey(nameof(Accept));
        internal static LogInfoKey ClientId => new MyLogInfoKey(nameof(ClientId));
        internal static LogInfoKey ContentLength => new MyLogInfoKey(nameof(ContentLength));
        internal static LogInfoKey ContentType => new MyLogInfoKey(nameof(ContentType));
        internal static LogInfoKey ElapsedMilliseconds => new MyLogInfoKey(nameof(ElapsedMilliseconds));
        internal static LogInfoKey Host => new MyLogInfoKey(nameof(Host));
        internal static LogInfoKey Hostname => new MyLogInfoKey(nameof(Hostname));
        internal static LogInfoKey HmacToken => new MyLogInfoKey(nameof(HmacToken), true);
        internal static LogInfoKey IpAddress => new MyLogInfoKey(nameof(IpAddress));
        internal static LogInfoKey Method => new MyLogInfoKey(nameof(Method));
        internal static LogInfoKey Path => new MyLogInfoKey(nameof(Path));
        internal static LogInfoKey Protocol => new MyLogInfoKey(nameof(Protocol));
        internal static LogInfoKey QueryString => new MyLogInfoKey(nameof(QueryString));
        internal static LogInfoKey RequestId => new MyLogInfoKey(nameof(RequestId));
        internal static LogInfoKey StatusCode => new MyLogInfoKey(nameof(StatusCode));
        internal static LogInfoKey Timestamp => new MyLogInfoKey(nameof(Timestamp));
        internal static LogInfoKey UserAgent => new MyLogInfoKey(nameof(UserAgent));
    }
}
