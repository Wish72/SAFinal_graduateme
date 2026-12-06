using System.Globalization;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SAFinal.Server.Controllers;
using SAFinal.Server.Models;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Chat;
using SAFinal.Server.Services.Progress;
using SAFinal.Server.Services.Common;
using SAFinal.Server.Services.Seeding;

namespace SAFinal.Server
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            // 沒有請求語言（背景工作、啟動時）一律用中文；請求中的語言由 RequestLocalization 依 Accept-Language 設定
            CultureInfo.DefaultThreadCurrentUICulture = Msg.Chinese;
            CultureInfo.DefaultThreadCurrentCulture = Msg.Chinese;

            var builder = WebApplication.CreateBuilder(args);

            builder.Services.AddControllers(o => o.Filters.Add<ApiExceptionFilter>())
                .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
                .ConfigureApiBehaviorOptions(o =>
                {
                    // 請求格式錯誤（例如列舉值不存在）也走統一錯誤格式
                    o.InvalidModelStateResponseFactory = ctx =>
                    {
                        // 只留 JSON 欄位路徑（以 $ 開頭）的錯誤，參數層級的重複訊息不輸出
                        var errors = ctx.ModelState.Where(e => e.Value?.Errors.Count > 0 && e.Key.StartsWith('$'))
                            .ToDictionary(e => e.Key.TrimStart('$', '.') is { Length: > 0 } k ? k : "body", _ => Msg.T("格式不正確", "Invalid format"));
                        if (errors.Count == 0) errors["body"] = Msg.T("格式不正確", "Invalid format");
                        return new BadRequestObjectResult(new ApiError(Msg.T("資料格式不正確", "The request data is not in the correct format."), null, errors));
                    };
                });
            builder.Services.AddDbContext<SAFinalContext>(options =>
                options.UseSqlServer(builder.Configuration.GetConnectionString("SAFinalDatabase")));
            builder.Services.AddSingleton<CourseCatalog>();
            builder.Services.AddSingleton<DepartmentNames>();
            // 開課資料約 800KB，壓縮後約剩 1/5
            builder.Services.AddResponseCompression(o => o.EnableForHttps = true);
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen();

            // 所有業務時間都從 TimeProvider 取，測試（T-19）才能調時間
            builder.Services.AddSingleton(TimeProvider.System);

            // 登入：Identity + Cookie。RequireConfirmedEmail 的效果在 AccountService.AuthenticateAsync 明確處理（401／403 要區分）
            builder.Services.AddIdentity<Student, IdentityRole>(o =>
                {
                    o.Password.RequiredLength = 8;
                    o.Password.RequireDigit = false;
                    o.Password.RequireLowercase = false;
                    o.Password.RequireUppercase = false;
                    o.Password.RequireNonAlphanumeric = false;
                    o.Password.RequiredUniqueChars = 0;
                })
                .AddEntityFrameworkStores<SAFinalContext>()
                .AddDefaultTokenProviders();
            builder.Services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromHours(24)); // BR-09②
            // 帳號被刪除後 Cookie 立刻失效，不等預設的 30 分鐘
            builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);
            builder.Services.ConfigureApplicationCookie(o =>
            {
                o.Cookie.Name = "safinal.auth";
                o.Cookie.HttpOnly = true;
                o.Cookie.SameSite = SameSiteMode.Lax;
                o.ExpireTimeSpan = TimeSpan.FromDays(7);
                o.SlidingExpiration = true;
                // API 不做導向：未登入 401、無權限 403，導向登入頁是前端的事
                o.Events.OnRedirectToLogin = ctx =>
                {
                    ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return ctx.Response.WriteAsJsonAsync(new ApiError(Msg.T("請先登入", "Please sign in first.")));
                };
                o.Events.OnRedirectToAccessDenied = ctx =>
                {
                    ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return ctx.Response.WriteAsJsonAsync(new ApiError(Msg.T("無權限存取", "You do not have permission to access this.")));
                };
            });

            builder.Services.Configure<AuthOptions>(builder.Configuration.GetSection("Auth"));
            builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection("Smtp"));
            builder.Services.AddSingleton<DevMailbox>();
            builder.Services.AddSingleton<IEmailSender>(sp =>
                string.IsNullOrWhiteSpace(builder.Configuration["Smtp:Host"])
                    ? sp.GetRequiredService<DevMailbox>()
                    : ActivatorUtilities.CreateInstance<SmtpEmailSender>(sp));

            builder.Services.AddScoped<AccountService>();
            builder.Services.AddScoped<CurriculumResolver>();
            builder.Services.AddScoped<CurriculumCourseService>();
            builder.Services.AddScoped<EnrollmentService>();
            builder.Services.AddSingleton<CommonRulesProvider>();
            builder.Services.AddScoped<CommonService>();
            builder.Services.AddScoped<ProgressService>();

            // 課業諮詢（FR-09）：條文索引與限流是單例；LLM 金鑰放使用者祕密或環境變數 LLM__ApiKey，沒有就走摘錄模式
            builder.Services.Configure<LlmOptions>(builder.Configuration.GetSection("LLM"));
            builder.Services.AddSingleton<IKnowledgeIndexProvider, KnowledgeIndexProvider>();
            builder.Services.AddSingleton<ChatRateLimiter>();
            builder.Services.AddSingleton<DepartmentAliasSource>();
            // HttpClient.Timeout 只是上限（不短於 30 秒）；每次呼叫的逾時由 LlmCall.Timeout 控制（理解 10 秒、回答 30 秒，design D7）
            builder.Services.AddHttpClient<AnthropicLlmClient>((sp, c) => c.Timeout = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<LlmOptions>>().Value.HttpClientTimeout);
            builder.Services.AddHttpClient<OpenAiCompatibleLlmClient>((sp, c) => c.Timeout = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<LlmOptions>>().Value.HttpClientTimeout);
            builder.Services.AddTransient<ILlmClient>(sp =>
                LlmSelection.From(sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<LlmOptions>>().Value).Provider switch
                {
                    LlmOptions.OpenAi => sp.GetRequiredService<OpenAiCompatibleLlmClient>(),
                    LlmOptions.Anthropic => sp.GetRequiredService<AnthropicLlmClient>(),
                    _ => new NullLlmClient(),
                });
            builder.Services.AddScoped<ChatService>();

            builder.Services.AddScoped<DbSeeder>();
            builder.Services.AddHostedService<PendingAccountCleanupService>();

            var app = builder.Build();

            // 啟動時說明課業諮詢用哪個模式，避免設定錯了卻默默變成摘錄模式（不記錄金鑰）
            app.Logger.LogInformation("{Summary}", LlmSelection.From(
                app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<LlmOptions>>().Value).Summary);

            // 先 Migrate 並匯入種子資料，再開始接受請求
            await DbSeeder.RunAsync(app.Services);

            // 回應語言只看 Accept-Language：支援 zh-TW、en，預設 zh-TW；沒指定或不支援的語言回中文（不看查詢字串與 Cookie）
            var localization = Msg.RequestLocalizationOptions();
            app.UseRequestLocalization(localization);

            app.UseResponseCompression();

            app.UseDefaultFiles();
            app.UseStaticFiles();

            // Configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            app.UseHttpsRedirection();

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapControllers();

            app.MapFallbackToFile("/index.html");

            await app.RunAsync();
        }
    }
}
