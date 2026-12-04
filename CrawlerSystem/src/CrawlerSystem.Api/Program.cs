using CrawlerSystem.Engine.Extensions;
using CrawlerSystem.Infrastructure.Extensions;
using CrawlerSystem.Worker.Extensions;

var builder = WebApplication.CreateBuilder(args);

// 注册各层
builder.Services.AddControllers();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddCrawlerEngine(builder.Configuration);
builder.Services.AddCrawlerWorker();

// Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// CORS：供后续 Vue 前端跨域调用
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy => policy
        .AllowAnyOrigin()
        .AllowAnyHeader()
        .AllowAnyMethod());
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();
app.UseAuthorization();
app.MapControllers();

app.Run();
