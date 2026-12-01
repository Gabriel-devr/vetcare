using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Web;
using VetCare.Api.Controllers;
using VetCare.Cadastros.DTOs;
using VetCare.Contas.DTOs;
using VetCare.Shared.Paginacao;

namespace VetCare.Tests.Integracao;

/// <summary>REQ 03 (recuperação de senha), REQ 06 (veterinários, serviços, configuração) e auditoria.</summary>
public class Sprint2Tests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly VetCareApiFactory _factory = new();

    public Task InitializeAsync() => _factory.PopularAsync();
    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private async Task<HttpResponseMessage> LoginAsync(string email, string senha) =>
        await _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginDto(email, senha));

    private async Task<HttpClient> ClienteLogadoAsync(string email, string senha = VetCareApiFactory.Senha)
    {
        var resp = await LoginAsync(email, senha);
        resp.EnsureSuccessStatusCode();
        var login = (await resp.Content.ReadFromJsonAsync<LoginRespostaDto>(Json))!;
        var cliente = _factory.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);
        return cliente;
    }

    private static async Task<T> LerAsync<T>(HttpResponseMessage resp) =>
        (await resp.Content.ReadFromJsonAsync<T>(Json))!;

    // ---------- REQ 03 — Recuperação de senha ----------

    [Fact]
    public async Task Recuperacao_de_senha_com_link_do_email()
    {
        var anonimo = _factory.CreateClient();

        var resp = await anonimo.PostAsJsonAsync("/api/auth/recuperar-senha", new RecuperarSenhaDto("recepcao@vetcare.local"));
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var email = Assert.Single(_factory.Emails.Recuperacoes);
        Assert.Equal("recepcao@vetcare.local", email.Email);
        var query = HttpUtility.ParseQueryString(new Uri(email.Link).Query);
        Assert.Equal("recepcao@vetcare.local", query["email"]);
        var token = query["token"]!;

        // Senha fraca → 400 com a mensagem do Identity
        var fraca = await anonimo.PostAsJsonAsync("/api/auth/redefinir-senha",
            new RedefinirSenhaDto("recepcao@vetcare.local", token, "semnumero"));
        Assert.Equal(HttpStatusCode.BadRequest, fraca.StatusCode);

        var ok = await anonimo.PostAsJsonAsync("/api/auth/redefinir-senha",
            new RedefinirSenhaDto("recepcao@vetcare.local", token, "NovaSenha2030"));
        Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync("recepcao@vetcare.local", "NovaSenha2030")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync("recepcao@vetcare.local", VetCareApiFactory.Senha)).StatusCode);

        // O mesmo link não pode ser usado de novo (a troca de senha invalida o token)
        var reuso = await anonimo.PostAsJsonAsync("/api/auth/redefinir-senha",
            new RedefinirSenhaDto("recepcao@vetcare.local", token, "OutraSenha2030"));
        Assert.Equal(HttpStatusCode.BadRequest, reuso.StatusCode);
    }

    [Fact]
    public async Task Recuperacao_para_email_desconhecido_responde_igual_e_nao_envia()
    {
        var resp = await _factory.CreateClient()
            .PostAsJsonAsync("/api/auth/recuperar-senha", new RecuperarSenhaDto("ninguem@vetcare.local"));

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Empty(_factory.Emails.Recuperacoes);
    }

    [Fact]
    public async Task Token_invalido_retorna_400()
    {
        var resp = await _factory.CreateClient().PostAsJsonAsync("/api/auth/redefinir-senha",
            new RedefinirSenhaDto("recepcao@vetcare.local", "token-inventado", "NovaSenha2030"));
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    // ---------- REQ 06 — Veterinários ----------

    [Fact]
    public async Task Admin_cadastra_veterinario_com_crmv_e_ele_consegue_entrar()
    {
        var admin = await ClienteLogadoAsync("admin@vetcare.local");

        var resp = await admin.PostAsJsonAsync("/api/veterinarios",
            new CriarVeterinarioDto("Dra. Beatriz Melo", "beatriz.vet@vetcare.local", VetCareApiFactory.Senha, " crmv-ba   55555 ", "Cirurgia"));
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        var vet = await LerAsync<VeterinarioDto>(resp);
        Assert.Equal("CRMV-BA 55555", vet.Crmv);

        var lista = await admin.GetFromJsonAsync<List<VeterinarioDto>>("/api/veterinarios", Json);
        Assert.Contains(lista!, v => v.Id == vet.Id);

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync("beatriz.vet@vetcare.local", VetCareApiFactory.Senha)).StatusCode);

        // CRMV repetido (mesmo com outra grafia) → 409
        var duplicado = await admin.PostAsJsonAsync("/api/veterinarios",
            new CriarVeterinarioDto("Outro", "outro.vet@vetcare.local", VetCareApiFactory.Senha, "CRMV-BA 55555", null));
        Assert.Equal(HttpStatusCode.Conflict, duplicado.StatusCode);

        // Edição
        var editado = await admin.PutAsJsonAsync($"/api/veterinarios/{vet.Id}",
            new AtualizarVeterinarioDto("Dra. Beatriz Melo Santos", "beatriz.vet@vetcare.local", "CRMV-BA 55556", null));
        editado.EnsureSuccessStatusCode();
        var atualizado = await LerAsync<VeterinarioDto>(editado);
        Assert.Equal("Dra. Beatriz Melo Santos", atualizado.Nome);
        Assert.Null(atualizado.Especialidade);
    }

    [Fact]
    public async Task Perfil_veterinario_nao_e_criado_nem_trocado_pela_tela_de_usuarios()
    {
        var admin = await ClienteLogadoAsync("admin@vetcare.local");

        var criar = await admin.PostAsJsonAsync("/api/usuarios",
            new CriarUsuarioDto("Sem CRMV", "semcrmv@vetcare.local", VetCareApiFactory.Senha, "Veterinario"));
        Assert.Equal(HttpStatusCode.BadRequest, criar.StatusCode);

        var ana = (await admin.GetFromJsonAsync<List<VeterinarioDto>>("/api/veterinarios", Json))!
            .Single(v => v.Email == "ana.vet@vetcare.local");
        var trocar = await admin.PutAsJsonAsync($"/api/usuarios/{ana.UsuarioId}",
            new AtualizarUsuarioDto(ana.Nome, ana.Email, "Recepcionista"));
        Assert.Equal(HttpStatusCode.BadRequest, trocar.StatusCode);
    }

    [Fact]
    public async Task Recepcionista_nao_cadastra_veterinario_403()
    {
        var recepcao = await ClienteLogadoAsync("recepcao@vetcare.local");
        var resp = await recepcao.PostAsJsonAsync("/api/veterinarios",
            new CriarVeterinarioDto("X", "x@vetcare.local", VetCareApiFactory.Senha, "CRMV-BA 1", null));
        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    // ---------- REQ 06 — Serviços ----------

    [Fact]
    public async Task Admin_cria_edita_e_desativa_servico()
    {
        var admin = await ClienteLogadoAsync("admin@vetcare.local");

        var resp = await admin.PostAsJsonAsync("/api/servicos", new SalvarServicoDto("Banho terapêutico", 80m, 45));
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        var servico = await LerAsync<ServicoDto>(resp);

        var duplicado = await admin.PostAsJsonAsync("/api/servicos", new SalvarServicoDto("banho TERAPÊUTICO", 10m, 30));
        Assert.Equal(HttpStatusCode.Conflict, duplicado.StatusCode);

        var invalido = await admin.PostAsJsonAsync("/api/servicos", new SalvarServicoDto("Relâmpago", 10m, 1));
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);

        var editado = await admin.PutAsJsonAsync($"/api/servicos/{servico.Id}", new SalvarServicoDto("Banho terapêutico", 95.5m, 60));
        Assert.Equal(95.5m, (await LerAsync<ServicoDto>(editado)).Preco);

        (await admin.PatchAsJsonAsync($"/api/servicos/{servico.Id}/ativo", new DefinirServicoAtivoDto(false))).EnsureSuccessStatusCode();
        var ativos = await admin.GetFromJsonAsync<List<ServicoDto>>("/api/servicos", Json);
        Assert.DoesNotContain(ativos!, s => s.Id == servico.Id);
        var todos = await admin.GetFromJsonAsync<List<ServicoDto>>("/api/servicos?somenteAtivos=false", Json);
        Assert.Contains(todos!, s => s.Id == servico.Id && !s.Ativo);
    }

    [Fact]
    public async Task Recepcionista_so_le_servicos_e_configuracao()
    {
        var recepcao = await ClienteLogadoAsync("recepcao@vetcare.local");

        Assert.Equal(HttpStatusCode.OK, (await recepcao.GetAsync("/api/servicos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await recepcao.PostAsJsonAsync("/api/servicos", new SalvarServicoDto("Tosa", 60m, 60))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await recepcao.PutAsJsonAsync("/api/configuracao",
            new SalvarConfiguracaoDto("X", null, new(8, 0), new(18, 0), 7, null))).StatusCode);
    }

    // ---------- REQ 06 — Configuração ----------

    [Fact]
    public async Task Admin_altera_configuracao_e_horario_invalido_retorna_400()
    {
        var admin = await ClienteLogadoAsync("admin@vetcare.local");

        var invalido = await admin.PutAsJsonAsync("/api/configuracao",
            new SalvarConfiguracaoDto("VetCare", null, new(18, 0), new(8, 0), 7, null));
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);

        var ok = await admin.PutAsJsonAsync("/api/configuracao",
            new SalvarConfiguracaoDto("Clínica VetCare Centro", "(71) 3000-0000", new(7, 30), new(19, 0), 10, "contato@vetcare.local"));
        ok.EnsureSuccessStatusCode();

        var config = await admin.GetFromJsonAsync<ConfiguracaoDto>("/api/configuracao", Json);
        Assert.Equal("Clínica VetCare Centro", config!.NomeClinica);
        Assert.Equal(new TimeOnly(7, 30), config.HorarioAbertura);
        Assert.Equal(10, config.DiasAntecedenciaLembreteVacina);
    }

    // ---------- Auditoria ----------

    [Fact]
    public async Task Alteracoes_e_logins_ficam_na_auditoria_e_so_admin_consulta()
    {
        var recepcao = await ClienteLogadoAsync("recepcao@vetcare.local");
        var recepcaoId = (await recepcao.GetFromJsonAsync<UsuarioDto>("/api/auth/me", Json))!.Id;

        var tutor = await LerAsync<TutorDto>(await recepcao.PostAsJsonAsync("/api/tutores",
            new SalvarTutorDto("Paulo Auditado", "111.444.777-35", "(71) 98888-0000", null, null)));
        (await recepcao.PutAsJsonAsync($"/api/tutores/{tutor.Id}",
            new SalvarTutorDto("Paulo Auditado Silva", "111.444.777-35", "(71) 98888-0000", null, null))).EnsureSuccessStatusCode();
        await LoginAsync("recepcao@vetcare.local", "SenhaErrada1");

        Assert.Equal(HttpStatusCode.Forbidden, (await recepcao.GetAsync("/api/auditoria")).StatusCode);

        var admin = await ClienteLogadoAsync("admin@vetcare.local");
        var registros = (await admin.GetFromJsonAsync<PaginaResultado<RegistroAuditoriaDto>>(
            $"/api/auditoria?entidade=Tutor&entidadeId={tutor.Id}", Json))!.Itens;

        Assert.Contains(registros, r => r.Acao == "Criado" && r.UsuarioId == recepcaoId);
        var alteracao = Assert.Single(registros, r => r.Acao == "Alterado");
        Assert.Contains("Paulo Auditado Silva", alteracao.Detalhes);
        Assert.DoesNotContain("Cpf", alteracao.Detalhes); // só o que mudou

        var falhas = (await admin.GetFromJsonAsync<PaginaResultado<RegistroAuditoriaDto>>("/api/auditoria?acao=LoginFalha", Json))!;
        Assert.Contains(falhas.Itens, r => r.UsuarioId == recepcaoId);

        // Hash de senha nunca vai para a auditoria
        var usuarios = (await admin.GetFromJsonAsync<PaginaResultado<RegistroAuditoriaDto>>(
            "/api/auditoria?entidade=Usuario&tamanhoPagina=100", Json))!;
        Assert.All(usuarios.Itens, r => Assert.DoesNotContain("PasswordHash", r.Detalhes ?? ""));
    }
}
