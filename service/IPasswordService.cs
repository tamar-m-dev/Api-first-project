namespace service
{
    public interface IPasswordService
    {
        Task<int> CheckPassword(string? password);
    }
}