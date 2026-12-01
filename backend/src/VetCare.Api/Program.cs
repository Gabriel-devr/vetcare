using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using VetCare.Agenda;
using VetCare.Api.Data;
using VetCare.Api.Data.Auditoria;
using VetCare.Api.Infra;
using VetCare.Cadastros;
using VetCare.Contas;
using VetCare.Financeiro;
using VetCare.Notificacoes;
using VetCare.Prontuario;
using VetCare.Relatorios;
using VetCare.Shared.Auditoria;
using VetCare.Shared.Tempo;

var builder = WebApplication.CreateBuilder(args);

// ---------- Banco: PostgreSQL no Supabase via EF Core (ADR 004) ----------
// A auditoria (ADR 005) é um SaveChangesInterceptor: toda gravação passa por ele.
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<AuditoriaInterceptor>();
builder.Services.AddDbContext<VetCareDbContext>((sp, o) => o
    .UseNpgsql(builder.Configuration.GetConnectionString("Supabase"),
        npg => npg.EnableRetryOnFailure(maxRetryCount: 3))
    .AddInterceptors(sp.GetRequiredService<AuditoriaInterceptor>()));
builder.Services.AddScoped<IAuditoria, ServicoAuditoria>();
// Os módulos dependem de DbContext (não conhecem o VetCareDbContext do host).
builder.Services.AddScoped<DbContext>(sp => sp.GetRequiredService<VetCareDbContext>());

// ---------- Infra comum ----------
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IRelogioClinica>(sp => new RelogioClinica(
    sp.GetRequiredService<TimeProvider>(),
    TimeZoneInfo.FindSystemTimeZoneById(builder.Configuration["Clinica:FusoHorario"] ?? "America/Bahia")));

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<TratadorDeErros>();
builder.Services.AddSwaggerVetCare();
builder.Services.AddHealthChecks().AddDbContextCheck<VetCareDbContext>("supabase");
builder.Services.AddCors(o => o.AddPolicy("frontend", p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:Origens").Get<string[]>() ?? ["http://localhost:5173"])
    .AllowAnyHeader()
    .AllowAnyMethod()));

// ---------- Módulos (monólito modular, ADR 001) ----------
builder.Services.AddContasModule<VetCareDbContext>(builder.Configuration); // Identity + JWT
builder.Services.AddCadastrosModule();
builder.Services.AddNotificacoesModule(builder.Configuration); // SMTP (MailKit)
builder.Services.AddAgendaModule();
builder.Services.AddProntuarioModule(builder.Configuration); // atendimentos, vacinas, anexos (Storage) e lembretes
builder.Services.AddFinanceiroModule(); // pagamentos e despesas
builder.Services.AddRelatoriosModule(); // dashboard e relatórios (somente leitura)

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.DocumentTitle = "VetCare API");
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseCors("frontend");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = (http, relatorio) =>
    {
        http.Response.ContentType = "application/json";
        return http.Response.WriteAsync(JsonSerializer.Serialize(new
        {
            status = relatorio.Status.ToString(),
            checks = relatorio.Entries.ToDictionary(e => e.Key, e => e.Value.Status.ToString()),
        }));
    },
});
app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();

await app.ExecutarSeedAsync();
app.Run();

/// <summary>Exposto para os testes de integração (WebApplicationFactory).</summary>
public partial class Program;
