using ASI.Basecode.Data.Interfaces;
using ASI.Basecode.Data.Models;
using ASI.Basecode.Services.Interfaces;
using ASI.Basecode.Services.Manager;
using ASI.Basecode.Services.ServiceModels;
using AutoMapper;
using System;
using System.IO;
using System.Linq;
using static ASI.Basecode.Resources.Constants.Enums;

namespace ASI.Basecode.Services.Services
{
    public class UserService : IUserService
    {
        private readonly IUserRepository _repository;
        private readonly IMapper _mapper;

        public UserService(IUserRepository repository, IMapper mapper)
        {
            _mapper = mapper;
            _repository = repository;
        }

        public LoginResult AuthenticateUser(string userId, string password, ref User user)
        {
            user = null;
            if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(password))
            {
                return LoginResult.Failed;
            }

            var cleanUserId = userId.Trim();
            var passwordKey = PasswordManager.EncryptPassword(password);

            user = _repository.GetUsers().FirstOrDefault(x =>
                (x.StudentNumber == cleanUserId || x.Email == cleanUserId || x.UserId == cleanUserId) &&
                x.PasswordHash == passwordKey);

            return user != null ? LoginResult.Success : LoginResult.Failed;
        }

        public void AddUser(UserViewModel model)
        {
            var studentNumber = !string.IsNullOrWhiteSpace(model.StudentIdNumber) 
                ? model.StudentIdNumber.Trim() 
                : model.UserId?.Trim();
            var email = model.Email?.Trim();

            if (_repository.GetUsers().Any(x => (studentNumber != null && x.StudentNumber == studentNumber) || (email != null && x.Email == email)))
            {
                throw new InvalidDataException(Resources.Messages.Errors.UserExists);
            }

            var user = new User
            {
                UserId = "Student", // References dbo.roles.id
                StudentNumber = studentNumber,
                FirstName = model.FirstName?.Trim() ?? string.Empty,
                LastName = model.LastName?.Trim() ?? string.Empty,
                Email = email ?? string.Empty,
                PasswordHash = PasswordManager.EncryptPassword(model.Password),
                Status = "Active",
                CreatedTime = DateTime.Now,
                UpdatedTime = DateTime.Now
            };

            _repository.AddUser(user);
        }
    }
}
