using System.Runtime.InteropServices;

namespace BilgisayarSaglikKontrol.Agent.Telemetry;

internal static class WindowsLoggedOnUserReader
{
    private static readonly IntPtr CurrentServerHandle = IntPtr.Zero;

    public static string? Read()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        IntPtr sessionsBuffer = IntPtr.Zero;
        try
        {
            if (!WTSEnumerateSessions(
                    CurrentServerHandle,
                    0,
                    1,
                    out sessionsBuffer,
                    out int sessionCount))
            {
                return null;
            }

            int structureSize = Marshal.SizeOf<WtsSessionInfo>();
            var sessions = new List<WtsSessionInfo>(sessionCount);
            for (int index = 0; index < sessionCount; index++)
            {
                IntPtr current = IntPtr.Add(sessionsBuffer, index * structureSize);
                sessions.Add(Marshal.PtrToStructure<WtsSessionInfo>(current));
            }

            foreach (WtsSessionInfo session in sessions
                         .Where(item => item.State is WtsConnectState.Active or WtsConnectState.Connected)
                         .OrderBy(item => item.State == WtsConnectState.Active ? 0 : 1))
            {
                string? userName = QuerySessionText(session.SessionId, WtsInfoClass.UserName);
                if (string.IsNullOrWhiteSpace(userName))
                {
                    continue;
                }

                string? domainName = QuerySessionText(session.SessionId, WtsInfoClass.DomainName);
                return string.IsNullOrWhiteSpace(domainName)
                    ? userName
                    : $"{domainName}\\{userName}";
            }
        }
        catch (DllNotFoundException)
        {
            return null;
        }
        catch (EntryPointNotFoundException)
        {
            return null;
        }
        finally
        {
            if (sessionsBuffer != IntPtr.Zero)
            {
                WTSFreeMemory(sessionsBuffer);
            }
        }

        return null;
    }

    private static string? QuerySessionText(int sessionId, WtsInfoClass infoClass)
    {
        IntPtr valueBuffer = IntPtr.Zero;
        try
        {
            if (!WTSQuerySessionInformation(
                    CurrentServerHandle,
                    sessionId,
                    infoClass,
                    out valueBuffer,
                    out int bytesReturned) ||
                valueBuffer == IntPtr.Zero ||
                bytesReturned <= sizeof(char))
            {
                return null;
            }

            return Marshal.PtrToStringUni(valueBuffer)?.Trim();
        }
        finally
        {
            if (valueBuffer != IntPtr.Zero)
            {
                WTSFreeMemory(valueBuffer);
            }
        }
    }

    [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WTSEnumerateSessions(
        IntPtr serverHandle,
        int reserved,
        int version,
        out IntPtr sessionInfo,
        out int count);

    [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WTSQuerySessionInformation(
        IntPtr serverHandle,
        int sessionId,
        WtsInfoClass infoClass,
        out IntPtr buffer,
        out int bytesReturned);

    [DllImport("wtsapi32.dll")]
    private static extern void WTSFreeMemory(IntPtr memory);

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct WtsSessionInfo
    {
        public readonly int SessionId;
        public readonly IntPtr WinStationName;
        public readonly WtsConnectState State;
    }

    private enum WtsConnectState
    {
        Active,
        Connected
    }

    private enum WtsInfoClass
    {
        UserName = 5,
        DomainName = 7
    }
}
