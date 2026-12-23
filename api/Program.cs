using DotNetEnv;
using Microsoft.EntityFrameworkCore;
using NLog.Web;
using service;
using repository;
namespace api
{
    public class Program
    {
        public static void Main(string[] args)
        {
            // Loads .env (searching up from the current folder) into environment variables,
            // so ConnectionStrings__DefaultConnection becomes ConnectionStrings:DefaultConnection.
            Env.TraversePath().Load();

            var builder = WebApplication.CreateBuilder(args);
            string connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException(
                    "ConnectionStrings__DefaultConnection is missing. Add it to the .env file in the project root (see .env.example).");
            builder.Logging.AddFilter(
            "Microsoft.AspNetCore.StaticFiles",
            LogLevel.Debug);
            // Add services to the container.
            builder.Services.AddAutoMapper(AppDomain.CurrentDomain.GetAssemblies());
            builder.Services.AddControllers();
            // Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen();
            builder.Services.AddOpenApi();
            builder.Services.AddDbContext<my_shopContext>(options => options.UseSqlServer(connectionString),ServiceLifetime.Transient);
            builder.Services.AddScoped<IUserRepository, UserRepository>();
            builder.Services.AddScoped<IUserService, UserService>();
            builder.Services.AddScoped<IPasswordService, PasswordService>();
            builder.Services.AddScoped<IProductService, ProductService>();
            builder.Services.AddScoped<ICategoryService, CategoryService>();
            builder.Services.AddScoped<IOrderService, OrderService>();
            builder.Services.AddScoped<IOrderRepository, OrderRepository>();
            //Typo in the names: Repositpry should be Repository (in the interface, the class and the file names)
            builder.Services.AddScoped<ICategoryRepositpry, CategoryRepositpry>();
            builder.Services.AddScoped<IProductRepository, ProductRepository>();
            builder.Host.UseNLog();

            var app = builder.Build();

            app.UseHttpsRedirection();

            app.UseStaticFiles();

            app.UseRouting();

            if (app.Environment.IsDevelopment())
            {
                app.MapOpenApi();
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            app.UseAuthorization();

            app.MapControllers();

            app.Run();
        }
    }
}