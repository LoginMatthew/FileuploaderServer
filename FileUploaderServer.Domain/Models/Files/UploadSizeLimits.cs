namespace FileUploaderServer.Models;

public sealed record UploadSizeLimits(int MaxFileSizeMiB, int MaxBatchSizeMiB)
{
    public const int HardMaxFileMiB = 25;
    public const int HardMaxBatchMiB = 100;
    public const long BytesPerMiB = 1024L * 1024;
}
