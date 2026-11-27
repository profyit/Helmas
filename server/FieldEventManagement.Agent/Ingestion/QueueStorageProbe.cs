using FieldEventManagement.Agent.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Agent.Ingestion;

public sealed record StorageMeasurement(long StorageBytes, long FreeDiskBytes);
public interface IQueueStorageProbe { StorageMeasurement Measure(); }

public sealed class QueueStorageProbe(AgentDbContext database) : IQueueStorageProbe
{
    public StorageMeasurement Measure()
    {
        var path = Path.GetFullPath(new SqliteConnectionStringBuilder(database.Database.GetConnectionString()).DataSource);
        long size = 0;
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var file = new FileInfo(path + suffix);
            if (file.Exists) size = checked(size + file.Length);
        }
        return new(size, new DriveInfo(Path.GetDirectoryName(path)!).AvailableFreeSpace);
    }
}
