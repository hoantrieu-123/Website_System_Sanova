using Sanova.Web.Infrastructure;

// Web quản trị SANOVA (ASP.NET Core MVC). Mọi dữ liệu đi qua API /api/v1 — cùng API với app Android,
// nên quyền, nhật ký và kiểm tra phiên bản vẫn do máy chủ API quyết định.
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSanovaWeb(builder.Configuration, builder.Environment);

var app = builder.Build();
app.UseSanovaWeb();
app.Run();

public partial class Program;
