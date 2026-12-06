using FieldEventManagement.Agent.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Agent.Ingestion;

public sealed record StorageMeasurement(long StorageBytes, long FreeDiskBytes);
public interface IQueueStorageProbe { Task<StorageMeasurement> MeasureAsync(CancellationToken cancellationToken); }

public sealed class QueueStorageProbe(AgentDbContext database) : IQueueStorageProbe
{
    private const int SqlServerPageSizeBytes = 8192;

    public async Task<StorageMeasurement> MeasureAsync(CancellationToken cancellationToken)
    {
        if (database.Database.IsSqlServer())
            return await database.Database.SqlQuery<StorageMeasurement>($"""
                SELECT SUM(CONVERT(bigint, files.size)) * {SqlServerPageSizeBytes} AS StorageBytes,
                    MIN(volumes.available_bytes) AS FreeDiskBytes
                FROM sys.database_files AS files
                CROSS APPLY sys.dm_os_volume_stats(DB_ID(), files.file_id) AS volumes
                """).SingleAsync(cancellationToken);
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
