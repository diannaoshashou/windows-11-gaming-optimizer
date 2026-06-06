using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace Windows11GamingOptimizer;

internal sealed class SignatureVerificationResult
{
    public bool IsTrusted { get; set; }
    public string Publisher { get; set; } = "";
    public string Thumbprint { get; set; } = "";
    public string Details { get; set; } = "";
}

internal static class SignatureTools
{
    private static readonly Guid WinTrustActionGenericVerifyV2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

    public static SignatureVerificationResult VerifyMicrosoftSignedFile(string filePath)
    {
        var result = new SignatureVerificationResult();
        if (!File.Exists(filePath))
        {
            result.Details = "File does not exist.";
            return result;
        }

        var trustStatus = VerifyWinTrust(filePath);
        result.Details = "WinVerifyTrust status: " + trustStatus;
        if (trustStatus != 0)
        {
            return result;
        }

        try
        {
            using var certificate = new X509Certificate2(X509Certificate.CreateFromSignedFile(filePath));
            result.Publisher = certificate.GetNameInfo(X509NameType.SimpleName, false);
            result.Thumbprint = certificate.Thumbprint ?? "";
            var subject = certificate.Subject ?? "";
            var publisherText = result.Publisher + " " + subject;
            if (publisherText.Contains("Microsoft", StringComparison.OrdinalIgnoreCase) ||
                publisherText.Contains("Sysinternals", StringComparison.OrdinalIgnoreCase))
            {
                result.IsTrusted = true;
                result.Details += "; publisher accepted: " + result.Publisher;
            }
            else
            {
                result.Details += "; publisher rejected: " + result.Publisher;
            }
        }
        catch (Exception ex)
        {
            result.Details += "; certificate read failed: " + ex.Message;
        }

        return result;
    }

    private static uint VerifyWinTrust(string filePath)
    {
        var fileInfo = new WINTRUST_FILE_INFO
        {
            cbStruct = (uint)Marshal.SizeOf<WINTRUST_FILE_INFO>(),
            pcwszFilePath = filePath
        };

        var data = new WINTRUST_DATA
        {
            cbStruct = (uint)Marshal.SizeOf<WINTRUST_DATA>(),
            dwUIChoice = 2,
            fdwRevocationChecks = 0,
            dwUnionChoice = 1,
            dwStateAction = 0,
            dwProvFlags = 0x00000010,
            dwUIContext = 0
        };

        var fileInfoPtr = Marshal.AllocHGlobal(Marshal.SizeOf<WINTRUST_FILE_INFO>());
        try
        {
            Marshal.StructureToPtr(fileInfo, fileInfoPtr, false);
            data.pFile = fileInfoPtr;
            return WinVerifyTrust(IntPtr.Zero, WinTrustActionGenericVerifyV2, ref data);
        }
        finally
        {
            Marshal.FreeHGlobal(fileInfoPtr);
        }
    }

    [DllImport("wintrust.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern uint WinVerifyTrust(IntPtr hwnd, [MarshalAs(UnmanagedType.LPStruct)] Guid pgActionID, ref WINTRUST_DATA pWVTData);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private sealed class WINTRUST_FILE_INFO
    {
        public uint cbStruct;
        public string pcwszFilePath = "";
        public IntPtr hFile = IntPtr.Zero;
        public IntPtr pgKnownSubject = IntPtr.Zero;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WINTRUST_DATA
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        public IntPtr pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
    }
}
