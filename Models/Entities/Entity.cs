namespace QuanLyKhoKCN.Models.Entities;

public abstract class Entity
{
    public int Id { get; set; }
    public DateTimeOffset NgayTao { get; set; } = DateTimeOffset.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}
