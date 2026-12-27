namespace Jobs.Domain.Interfaces;

public interface IExportFileStore
{
    Stream Create(string key);
    Stream OpenRead(string key);
    bool Exists(string key);
    long GetLength(string key);
    void Move(string sourceKey, string destinationKey);
    void Delete(string key);
}
