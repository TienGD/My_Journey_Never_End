/// <summary>
/// Giao diện cho các thành phần con bên trong LevelPart cần làm mới trạng thái mỗi khi lấy ra từ Object Pool.
/// </summary>
public interface IPoolable
{
    void OnSpawnFromPool();
}
