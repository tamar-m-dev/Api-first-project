using Microsoft.EntityFrameworkCore;
using entiti;

namespace repository
{
    public class UserRepository : IUserRepository
    {
        my_shopContext _context;
        public UserRepository(my_shopContext _context)
        {
            this._context = _context;
        }
        public async Task<User> GetUsersById(int id)
        {
            return await _context.Users.FindAsync(id);
        }

        public async Task<User> CreateUser(User user)
        {
            await _context.Users.AddAsync(user);
            await _context.SaveChangesAsync();
            return user;
        }

        // The database collation (Hebrew_CI_AS) is case-insensitive, so the password comparison
        // forces a case-sensitive collation. The email stays case-insensitive on purpose.
        private const string CaseSensitiveCollation = "Hebrew_CS_AS";

        public async Task<User> LoginUser(User logUser)
        {
            return await _context.Users.FirstOrDefaultAsync(u =>
                u.Email == logUser.Email &&
                EF.Functions.Collate(u.Password, CaseSensitiveCollation) == logUser.Password);
        }

        public async Task ChangeUser(User user)
        {
            _context.Users.Update(user);
            await _context.SaveChangesAsync();
        }
    }
}