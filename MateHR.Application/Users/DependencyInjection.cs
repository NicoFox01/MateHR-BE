using MateHR.Application.Users.Commands;
using MateHR.Application.Users.Commands.Recruiter;
using MateHR.Application.Users.Interfaces;
using MateHR.Application.Users.Queries;
using MateHR.Application.Users.Queries.Recruiter;
using MateHR.Application.Users.Services;
using Microsoft.Extensions.DependencyInjection;

namespace MateHR.Application.Users
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddUsers(this IServiceCollection services)
        {
            services.AddScoped<ILoginUser, LoginUser>();
            services.AddScoped<ILogoutUser, LogoutUser>();
            services.AddScoped<IRefreshAccessToken, RefreshAccessToken>();
            services.AddScoped<ICreateUser, CreateUser>();
            services.AddScoped<IGetCurrentUser, GetCurrentUser>();
            services.AddScoped<IGetUsers, GetUsers>();
            services.AddScoped<IChangeUserStatus, ChangeUserStatus>();
            services.AddScoped<IUserProvisioningService, UserProvisioningService>();
            services.AddScoped<ICreateRecruiter, CreateRecruiter>();
            services.AddScoped<IUpdateRecruiter, UpdateRecruiter>();
            services.AddScoped<IActivateRecruiter, ActivateRecruiter>();
            services.AddScoped<IDeactivateRecruiter, DeactivateRecruiter>();
            services.AddScoped<IGetRecruiterById, GetRecruiterById>();
            services.AddScoped<IGetRecruiters, GetRecruiters>();
            services.AddScoped<IUpdateUser, UpdateUser>();
            services.AddScoped<IGetUserById, GetUserById>();

            return services;
        }
    }
}