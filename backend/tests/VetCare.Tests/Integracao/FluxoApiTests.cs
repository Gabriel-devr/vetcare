using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using VetCare.Agenda.DTOs;
using VetCare.Agenda.Entities;
using VetCare.Cadastros.DTOs;
using VetCare.Contas.DTOs;
using VetCare.Shared.Paginacao;

namespace VetCare.Tests.Integracao;

/// <summary>Testes ponta a ponta pela API (HTTP → Controller → Service → EF Core InMemory).</summary>
public class FluxoApiTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly VetCareApiFactory _factory = new();

    public Task InitializeAsync() => _factory.PopularAsync();
    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private async Task<HttpClient> ClienteLogadoAsync(string email)
    {
        var cliente = _factory.CreateClient();
        var resp = await cliente.PostAsJsonAsync("/api/auth/login", new LoginDto(email, VetCareApiFactory.Senha));
        resp.EnsureSuccessStatusCode();
        var login = (await resp.Content.ReadFromJsonAsync<LoginRespostaDto>(Json))!;
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);
        return cliente;
    }

    private static async Task<T> LerAsync<T>(HttpResponseMessage resp) =>
        (await resp.Content.ReadFromJsonAsync<T>(Json))!;

    // ---------- REQ 01 ----------

    [Fact]
    public async Task Login_com_senha_errada_retorna_401()
    {
        var resp = await _factory.CreateClient()
            .PostAsJsonAsync("/api/auth/login", new LoginDto("admin@vetcare.local", "Errada123"));
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Fact]
    public async Task Rota_protegida_sem_token_retorna_401()
    {
        var resp = await _factory.CreateClient().GetAsync("/api/tutores");
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    // ---------- REQ 02 ----------

    [Fact]
    public async Task Admin_cria_usuario_e_usuario_desativado_nao_loga()
    {
        var admin = await ClienteLogadoAsync("admin@vetcare.local");

        var criado = await admin.PostAsJsonAsync("/api/usuarios",
            new CriarUsuarioDto("Nova Recepcionista", "nova@vetcare.local", VetCareApiFactory.Senha, "Recepcionista"));
        Assert.Equal(HttpStatusCode.Created, criado.StatusCode);
        var usuario = await LerAsync<UsuarioDto>(criado);

        (await admin.PatchAsJsonAsync($"/api/usuarios/{usuario.Id}/ativo", new DefinirAtivoDto(false))).EnsureSuccessStatusCode();

        var login = await _factory.CreateClient()
            .PostAsJsonAsync("/api/auth/login", new LoginDto("nova@vetcare.local", VetCareApiFactory.Senha));
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Fact]
    public async Task Recepcionista_nao_gerencia_usuarios_403()
    {
        var recepcao = await ClienteLogadoAsync("recepcao@vetcare.local");
        Assert.Equal(HttpStatusCode.Forbidden, (await recepcao.GetAsync("/api/usuarios")).StatusCode);
    }

    // ---------- REQ 04 / 05 / 07 / 09 / 08 ----------

    [Fact]
    public async Task Fluxo_completo_tutor_animal_agendamento_conflito_e_cancelamento()
    {
        var recepcao = await ClienteLogadoAsync("recepcao@vetcare.local");

        // REQ 04 — tutor (CPF com máscara é aceito e normalizado)
        var respTutor = await recepcao.PostAsJsonAsync("/api/tutores",
            new SalvarTutorDto("João Pereira", "111.444.777-35", "(71) 98888-7777", "joao@email.com", null));
        Assert.Equal(HttpStatusCode.Created, respTutor.StatusCode);
        var tutor = await LerAsync<TutorDto>(respTutor);
        Assert.Equal("11144477735", tutor.Cpf);

        // CPF duplicado → 409
        var duplicado = await recepcao.PostAsJsonAsync("/api/tutores",
            new SalvarTutorDto("Outro", "11144477735", "(71) 90000-0000", null, null));
        Assert.Equal(HttpStatusCode.Conflict, duplicado.StatusCode);

        // REQ 05 — animal
        var respAnimal = await recepcao.PostAsJsonAsync("/api/animais",
            new SalvarAnimalDto("Bidu", "Cachorro", "Beagle", Cadastros.Entities.SexoAnimal.Macho,
                new DateOnly(2022, 3, 1), 12.3m, null, tutor.Id));
        Assert.Equal(HttpStatusCode.Created, respAnimal.StatusCode);
        var animal = await LerAsync<AnimalDto>(respAnimal);

        var vet = (await recepcao.GetFromJsonAsync<List<VeterinarioDto>>("/api/veterinarios", Json))!.First();
        var servico = (await recepcao.GetFromJsonAsync<List<ServicoDto>>("/api/servicos", Json))!
            .First(s => s.DuracaoMinutos == 30);

        // REQ 09 — horários livres no dia seguinte (08:00–18:00, passo de 30 min = 20 horários)
        var horarios = await recepcao.GetFromJsonAsync<List<HorarioDisponivelDto>>(
            $"/api/consultas/horarios-disponiveis?veterinarioId={vet.Id}&data=2030-01-08&servicoId={servico.Id}", Json);
        Assert.Equal(20, horarios!.Count);

        // REQ 07 — agenda às 10:00
        var agendar = new AgendarConsultaDto(animal.Id, vet.Id, servico.Id, new DateTime(2030, 1, 8, 10, 0, 0));
        var respConsulta = await recepcao.PostAsJsonAsync("/api/consultas", agendar);
        Assert.Equal(HttpStatusCode.Created, respConsulta.StatusCode);
        var consulta = await LerAsync<ConsultaDto>(respConsulta);
        Assert.Equal(StatusConsulta.Agendada, consulta.Status);
        Assert.Equal("João Pereira", consulta.TutorNome);

        // Mesmo veterinário, horário sobreposto (10:15) → 409
        var conflito = await recepcao.PostAsJsonAsync("/api/consultas", agendar with { DataHora = new DateTime(2030, 1, 8, 10, 15, 0) });
        Assert.Equal(HttpStatusCode.Conflict, conflito.StatusCode);

        // O horário das 10:00 sumiu da lista de livres
        horarios = await recepcao.GetFromJsonAsync<List<HorarioDisponivelDto>>(
            $"/api/consultas/horarios-disponiveis?veterinarioId={vet.Id}&data=2030-01-08&servicoId={servico.Id}", Json);
        Assert.DoesNotContain(horarios!, h => h.Inicio == new DateTime(2030, 1, 8, 10, 0, 0));

        // REQ 09 — agenda do dia
        var agenda = await recepcao.GetFromJsonAsync<PaginaResultado<ConsultaDto>>("/api/consultas?data=2030-01-08", Json);
        Assert.Single(agenda!.Itens);

        // Tutor com animal cadastrado não pode ser excluído → 409
        Assert.Equal(HttpStatusCode.Conflict, (await recepcao.DeleteAsync($"/api/tutores/{tutor.Id}")).StatusCode);

        // REQ 08 — cancelar libera o horário
        (await recepcao.PatchAsJsonAsync($"/api/consultas/{consulta.Id}/cancelar", new CancelarConsultaDto("Tutor pediu remarcação")))
            .EnsureSuccessStatusCode();
        var reagendada = await recepcao.PostAsJsonAsync("/api/consultas", agendar);
        Assert.Equal(HttpStatusCode.Created, reagendada.StatusCode);
    }

    [Theory]
    [InlineData(2030, 1, 6, 10, 0)]  // dia anterior ao "agora" (passado)
    [InlineData(2030, 1, 8, 7, 30)]  // antes da abertura
    [InlineData(2030, 1, 8, 17, 45)] // termina depois das 18:00
    public async Task Agendamento_em_horario_invalido_retorna_400(int ano, int mes, int dia, int hora, int minuto)
    {
        var recepcao = await ClienteLogadoAsync("recepcao@vetcare.local");
        var animal = (await recepcao.GetFromJsonAsync<PaginaResultado<AnimalDto>>("/api/animais", Json))!.Itens.First();
        var vet = (await recepcao.GetFromJsonAsync<List<VeterinarioDto>>("/api/veterinarios", Json))!.First();
        var servico = (await recepcao.GetFromJsonAsync<List<ServicoDto>>("/api/servicos", Json))!.First(s => s.DuracaoMinutos == 30);

        var resp = await recepcao.PostAsJsonAsync("/api/consultas",
            new AgendarConsultaDto(animal.Id, vet.Id, servico.Id, new DateTime(ano, mes, dia, hora, minuto, 0)));

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task Veterinario_nao_agenda_e_so_ve_as_proprias_consultas()
    {
        var recepcao = await ClienteLogadoAsync("recepcao@vetcare.local");
        var animal = (await recepcao.GetFromJsonAsync<PaginaResultado<AnimalDto>>("/api/animais", Json))!.Itens.First();
        var vets = (await recepcao.GetFromJsonAsync<List<VeterinarioDto>>("/api/veterinarios", Json))!;
        var servico = (await recepcao.GetFromJsonAsync<List<ServicoDto>>("/api/servicos", Json))!.First();

        // Uma consulta para cada veterinário
        foreach (var v in vets)
            (await recepcao.PostAsJsonAsync("/api/consultas",
                new AgendarConsultaDto(animal.Id, v.Id, servico.Id, new DateTime(2030, 1, 8, 9, 0, 0)))).EnsureSuccessStatusCode();

        var ana = vets.Single(v => v.Email == "ana.vet@vetcare.local");
        var clienteAna = await ClienteLogadoAsync("ana.vet@vetcare.local");

        var agenda = await clienteAna.GetFromJsonAsync<PaginaResultado<ConsultaDto>>("/api/consultas", Json);
        Assert.All(agenda!.Itens, c => Assert.Equal(ana.Id, c.VeterinarioId));
        Assert.Single(agenda.Itens);

        var tentativa = await clienteAna.PostAsJsonAsync("/api/consultas",
            new AgendarConsultaDto(animal.Id, ana.Id, servico.Id, new DateTime(2030, 1, 8, 15, 0, 0)));
        Assert.Equal(HttpStatusCode.Forbidden, tentativa.StatusCode);
    }

    [Fact]
    public async Task Tutor_ve_somente_os_proprios_animais_e_consultas()
    {
        var tutor = await ClienteLogadoAsync("maria.tutor@vetcare.local");

        var meus = await tutor.GetFromJsonAsync<PaginaResultado<AnimalDto>>("/api/me/animais", Json);
        Assert.Equal(2, meus!.Total);
        Assert.All(meus.Itens, a => Assert.Equal("Maria Oliveira", a.TutorNome));

        Assert.Equal(HttpStatusCode.Forbidden, (await tutor.GetAsync("/api/animais")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await tutor.GetAsync("/api/me/consultas")).StatusCode);
    }
}
