using System;
using System.Runtime.InteropServices;
using System.Text;

namespace AdhdFocusOverlay;

// Generic credentials are scoped to this Windows user on this computer.
internal static class CredentialStore
{
    private const uint Generic = 1, LocalMachine = 2;
    private const int NotFound = 1168;
    private static string Target(Provider provider) => "FocuSee/API/" + provider;

    internal static string? Read(Provider provider)
    {
        if (!CredReadW(Target(provider), Generic, 0, out var address))
        {
            if (Marshal.GetLastWin32Error() == NotFound) return null;
            throw Failure();
        }
        try
        {
            var entry = Marshal.PtrToStructure<Credential>(address);
            if (entry.BlobSize is 0 or > 2048 || entry.BlobSize % 2 != 0) throw Failure();
            return Marshal.PtrToStringUni(entry.Blob, (int)entry.BlobSize / 2);
        }
        finally { CredFree(address); }
    }

    internal static void Save(Provider provider, string key)
    {
        var entry = new Credential
        {
            Type = Generic,
            TargetName = Target(provider),
            UserName = "FocuSee",
            Persist = LocalMachine,
            BlobSize = (uint)Encoding.Unicode.GetByteCount(key),
            Blob = Marshal.StringToCoTaskMemUni(key)
        };
        try
        {
            if (!CredWriteW(ref entry, 0)) throw Failure();
        }
        finally { Marshal.ZeroFreeCoTaskMemUnicode(entry.Blob); }
    }

    internal static void Delete(Provider provider)
    {
        if (!CredDeleteW(Target(provider), Generic, 0) && Marshal.GetLastWin32Error() != NotFound)
            throw Failure();
    }

    private static PlanningException Failure() => new("Windows-Anmeldeinformationsverwaltung nicht verfügbar.");

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Credential
    {
        public uint Flags, Type;
        public string? TargetName, Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint BlobSize;
        public IntPtr Blob;
        public uint Persist, AttributeCount;
        public IntPtr Attributes;
        public string? TargetAlias, UserName;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool CredReadW(string target, uint type, uint flags, out IntPtr entry);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool CredWriteW(ref Credential entry, uint flags);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool CredDeleteW(string target, uint type, uint flags);
    [DllImport("advapi32.dll")]
    private static extern void CredFree(IntPtr entry);
}
