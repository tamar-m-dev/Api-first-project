//This using isn't used in this file: you can remove it
using Zxcvbn;
using entiti;
using repository;
namespace service
{
    public class UserService : IUserService
    {
        IUserRepository userData;
        public UserService(IUserRepository userData)
        {
            this.userData = userData;
        }
        public async Task<User> GetUsersById(int id)
        {
            return await userData.GetUsersById(id);
        }

        public async Task<User> CreateUser(User user)
        {
            return await userData.CreateUser(user);
        }

        //The assignment asks to write a log message with ILogger when a user logs in: receive ILogger<UserService> in the constructor and call it here
        public async Task<User> LoginUser(User logUser)
        {
            return await userData.LoginUser(logUser);
        }

        public async Task ChangeUser(User user)
        {
            await userData.ChangeUser(user);
        }
    }


}