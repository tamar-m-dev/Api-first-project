using entiti;
using Zxcvbn;
namespace service
{
    public class PasswordService : IPasswordService
    {
        private const int EmptyPasswordScore = 0;

        public Task<int> CheckPassword(string? password)
        {
            // zxcvbn throws ArgumentOutOfRangeException on an empty string, so it must never see one.
            if (string.IsNullOrEmpty(password))
                return Task.FromResult(EmptyPasswordScore);

            return Task.FromResult(Core.EvaluatePassword(password).Score);
        }
    }
}
