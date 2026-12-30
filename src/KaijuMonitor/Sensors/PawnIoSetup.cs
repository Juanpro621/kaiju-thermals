using System;
using System.Diagnostics;
using System.IO;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;

namespace KaijuMonitor.Sensors;

/// <summary>
/// Runs the official PawnIO installer that is embedded in the exe. PawnIO is the signed kernel driver
/// LibreHardwareMonitor needs for CPU temperatures. Its own window stays visible on purpose: installing
/// a driver is something the user should see and agree to.
/// </summary>
public static class PawnIoSetup
{
    private const string ResourceName = "KaijuMonitor.PawnIO_setup.exe";

    /// <summary>
    /// Official PawnIO 2.2.0 release, https://github.com/namazso/PawnIO.Setup/releases/tag/2.2.0.
    /// Update this together with Assets/PawnIO_setup.exe.
    /// </summary>
    private const string ExpectedSha256 = "1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032";

    /// <summary>Shows the PawnIO installer and waits for it to close. The process must be elevated.</summary>
    public static void Run()
    {
        using var staged = new StagedInstaller();
        using Process? process = Process.Start(new ProcessStartInfo(staged.FilePath, "-install") { UseShellExecute = false });
        process?.WaitForExit();
    }

    /// <summary>
    /// The installer unpacked to disk, ready to run elevated. It goes into a folder only administrators can
    /// touch and stays open read-only while in use, so another program can't swap the file (or plant a DLL
    /// next to it) between the hash check and the launch.
    /// </summary>
    internal sealed class StagedInstaller : IDisposable
    {
        private readonly DirectoryInfo _folder;
        private readonly FileStream? _lock;

        public string FilePath { get; }

        public StagedInstaller()
        {
            string windowsTemp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp");
            _folder = AdminOnly().CreateDirectory(Path.Combine(windowsTemp, $"KaijuThermals-{Guid.NewGuid():N}"));
            FilePath = Path.Combine(_folder.FullName, "PawnIO_setup.exe");
            try
            {
                using (Stream resource = typeof(PawnIoSetup).Assembly.GetManifestResourceStream(ResourceName)
                           ?? throw new InvalidOperationException("The bundled PawnIO installer is missing."))
                using (var file = new FileStream(FilePath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    resource.CopyTo(file);
                }

                _lock = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                string actual = Convert.ToHexStringLower(SHA256.HashData(_lock));
                if (actual != ExpectedSha256)
                {
                    throw new InvalidOperationException("The bundled PawnIO installer failed its integrity check.");
                }
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            _lock?.Dispose();
            try
            {
                _folder.Delete(recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine(ex.Message);   // left for Windows' own temp cleanup
            }
        }

        private static DirectorySecurity AdminOnly()
        {
            var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            const InheritanceFlags inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;

            var security = new DirectorySecurity();
            security.SetOwner(admins);
            security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
            foreach (SecurityIdentifier sid in new[] { admins, system })
            {
                security.AddAccessRule(new FileSystemAccessRule(
                    sid, FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
            }
            return security;
        }
    }
}
