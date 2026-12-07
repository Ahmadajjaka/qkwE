namespace MAMO.Infrastructure.Persistence;

public sealed class AppDataPaths
{
    public string RootDirectory { get; }
    public string DataDirectory { get; }
    public string BackupsDirectory { get; }
    public string LogsDirectory { get; }
    public string SecurityDirectory { get; }
    public string DatabaseFilePath { get; }
    public string JwtSigningKeyPath { get; }

    public AppDataPaths(string? customRootDirectory = null)
    {
        RootDirectory = string.IsNullOrWhiteSpace(customRootDirectory)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MAMO_ERP")
            : customRootDirectory;

        DataDirectory = Path.Combine(RootDirectory, "Data");
        BackupsDirectory = Path.Combine(RootDirectory, "Backups");
        LogsDirectory = Path.Combine(RootDirectory, "Logs");
        SecurityDirectory = Path.Combine(RootDirectory, "Security");
        DatabaseFilePath = Path.Combine(DataDirectory, "mamo_erp.db");
        JwtSigningKeyPath = Path.Combine(SecurityDirectory, "local_jwt.key");
    }

    public void EnsureDirectoriesCreated()
    {
        Directory.CreateDirectory(RootDirectory);
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(BackupsDirectory);
        Directory.CreateDirectory(LogsDirectory);
        Directory.CreateDirectory(SecurityDirectory);
    }
}
