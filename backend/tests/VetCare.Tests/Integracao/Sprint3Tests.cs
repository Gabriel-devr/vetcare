using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using VetCare.Agenda.DTOs;
using VetCare.Agenda.Entities;
using VetCare.Cadastros.DTOs;
using VetCare.Contas.DTOs;
using VetCare.Prontuario.Contracts;
using VetCare.Prontuario.DTOs;
using VetCare.Shared.Paginacao;

namespace VetCare.Tests.Integracao;

/// <summary>REQ 10–13: atendimento, prescrições, adendos, histórico, vacinas, anexos e lembretes.</summary>
public class Sprint3Tests : IAsyncLifetime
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

    private static async Task<T> LerAsync<T>(HttpResponseMessage resp) => (await resp.Content.ReadFromJsonAsync<T>(Json))!;

    /// <summary>Cenário: animal da Maria (Thor) com consulta HOJE às 10:00 com a Dra. Ana.</summary>
    private async Task<(AnimalDto Thor, ConsultaDto Consulta, VeterinarioDto Ana)> CenarioAsync()
    {
        var recepcao = await ClienteLogadoAsync("recepcao@vetcare.local");
        var maria = await ClienteLogadoAsync("maria.tutor@vetcare.local");

        var thor = (await maria.GetFromJsonAsync<PaginaResultado<AnimalDto>>("/api/me/animais", Json))!.Itens.First(a => a.Nome == "Thor");
        var ana = (await recepcao.GetFromJsonAsync<List<VeterinarioDto>>("/api/veterinarios", Json))!.First(v => v.Email == "ana.vet@vetcare.local");
        var servico = (await recepcao.GetFromJsonAsync<List<ServicoDto>>("/api/servicos", Json))!.First(s => s.DuracaoMinutos == 30);

        var resp = await recepcao.PostAsJsonAsync("/api/consultas",
            new AgendarConsultaDto(thor.Id, ana.Id, servico.Id, new DateTime(2030, 1, 7, 10, 0, 0)));
        resp.EnsureSuccessStatusCode();
        return (thor, await LerAsync<ConsultaDto>(resp), ana);
    }

    private static RegistrarAtendimentoDto NovoAtendimento(Guid consultaId) => new(
        consultaId, "Coceira intensa", "Dermatite alérgica", "Banho medicamentoso", null, 28.7m, 38.5m,
        [new PrescricaoDto("Prednisolona", "10 mg", "12/12 h", "7 dias")]);

    // ---------- REQ 10 / 11 ----------

    [Fact]
    public async Task Veterinario_registra_atendimento_com_prescricao_e_a_consulta_fica_realizada()
    {
        var (thor, consulta, _) = await CenarioAsync();
        var ana = await ClienteLogadoAsync("ana.vet@vetcare.local");

        var resp = await ana.PostAsJsonAsync("/api/atendimentos", NovoAtendimento(consulta.Id));
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        var atendimento = await LerAsync<AtendimentoDto>(resp);
        Assert.Equal("Dermatite alérgica", atendimento.Diagnostico);
        Assert.Single(atendimento.Prescricoes);
        Assert.Equal(thor.Id, atendimento.AnimalId);

        var consultaDepois = await ana.GetFromJsonAsync<ConsultaDto>($"/api/consultas/{consulta.Id}", Json);
        Assert.Equal(StatusConsulta.Realizada, consultaDepois!.Status);

        // Registro sem edição: não existe PUT nem DELETE
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await ana.PutAsJsonAsync($"/api/atendimentos/{atendimento.Id}", NovoAtendimento(consulta.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await ana.DeleteAsync($"/api/atendimentos/{atendimento.Id}")).StatusCode);

        // Segundo registro para a mesma consulta → 409 (correção é por adendo)
        Assert.Equal(HttpStatusCode.Conflict, (await ana.PostAsJsonAsync("/api/atendimentos", NovoAtendimento(consulta.Id))).StatusCode);

        // REQ 11 — histórico do animal
        var historico = await ana.GetFromJsonAsync<PaginaResultado<HistoricoItemDto>>($"/api/animais/{thor.Id}/prontuario", Json);
        var item = Assert.Single(historico!.Itens);
        Assert.Equal(1, item.QuantidadePrescricoes);
    }

    [Fact]
    public async Task Outro_veterinario_e_recepcionista_nao_registram_nem_leem()
    {
        var (_, consulta, _) = await CenarioAsync();
        var carlos = await ClienteLogadoAsync("carlos.vet@vetcare.local");
        var recepcao = await ClienteLogadoAsync("recepcao@vetcare.local");
        var ana = await ClienteLogadoAsync("ana.vet@vetcare.local");

        Assert.Equal(HttpStatusCode.Forbidden, (await carlos.PostAsJsonAsync("/api/atendimentos", NovoAtendimento(consulta.Id))).StatusCode);

        var atendimento = await LerAsync<AtendimentoDto>(await ana.PostAsJsonAsync("/api/atendimentos", NovoAtendimento(consulta.Id)));
        Assert.Equal(HttpStatusCode.Forbidden, (await recepcao.GetAsync($"/api/atendimentos/{atendimento.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await recepcao.GetAsync($"/api/animais/{atendimento.AnimalId}/prontuario")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await recepcao.GetAsync($"/api/animais/{atendimento.AnimalId}/vacinas")).StatusCode);
    }

    [Fact]
    public async Task Consulta_cancelada_nao_recebe_atendimento()
    {
        var (_, consulta, _) = await CenarioAsync();
        var recepcao = await ClienteLogadoAsync("recepcao@vetcare.local");
        var ana = await ClienteLogadoAsync("ana.vet@vetcare.local");
        (await recepcao.PatchAsJsonAsync($"/api/consultas/{consulta.Id}/cancelar", new CancelarConsultaDto("Tutor desistiu"))).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostAsJsonAsync("/api/atendimentos", NovoAtendimento(consulta.Id))).StatusCode);
    }

    [Fact]
    public async Task Correcao_vira_adendo_e_so_o_veterinario_do_atendimento_escreve()
    {
        var (_, consulta, _) = await CenarioAsync();
        var ana = await ClienteLogadoAsync("ana.vet@vetcare.local");
        var carlos = await ClienteLogadoAsync("carlos.vet@vetcare.local");
        var atendimento = await LerAsync<AtendimentoDto>(await ana.PostAsJsonAsync("/api/atendimentos", NovoAtendimento(consulta.Id)));

        var resp = await ana.PostAsJsonAsync($"/api/atendimentos/{atendimento.Id}/adendos", new CriarAdendoDto("Peso correto: 29,1 kg."));
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var atualizado = await LerAsync<AtendimentoDto>(resp);
        var adendo = Assert.Single(atualizado.Adendos);
        Assert.Equal("Dra. Ana Souza", adendo.AutorNome);
        Assert.Equal(28.7m, atualizado.Peso); // o registro original continua intacto

        Assert.Equal(HttpStatusCode.Forbidden,
            (await carlos.PostAsJsonAsync($"/api/atendimentos/{atendimento.Id}/adendos", new CriarAdendoDto("Tentativa indevida"))).StatusCode);
    }

    [Fact]
    public async Task Tutor_ve_o_atendimento_do_proprio_animal_mas_nao_de_outro()
    {
        var (thor, consulta, _) = await CenarioAsync();
        var ana = await ClienteLogadoAsync("ana.vet@vetcare.local");
        var maria = await ClienteLogadoAsync("maria.tutor@vetcare.local");
        var recepcao = await ClienteLogadoAsync("recepcao@vetcare.local");
        var atendimento = await LerAsync<AtendimentoDto>(await ana.PostAsJsonAsync("/api/atendimentos", NovoAtendimento(consulta.Id)));

        Assert.Equal(HttpStatusCode.OK, (await maria.GetAsync($"/api/atendimentos/{atendimento.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await maria.GetAsync($"/api/animais/{thor.Id}/prontuario")).StatusCode);

        // Tutor não escreve
        Assert.Equal(HttpStatusCode.Forbidden, (await maria.PostAsJsonAsync("/api/atendimentos", NovoAtendimento(consulta.Id))).StatusCode);

        // Animal de outro tutor
        var joao = await LerAsync<TutorDto>(await recepcao.PostAsJsonAsync("/api/tutores",
            new SalvarTutorDto("João Pereira", "111.444.777-35", "(71) 98888-7777", "joao@email.com", null)));
        var outro = await LerAsync<AnimalDto>(await recepcao.PostAsJsonAsync("/api/animais",
            new SalvarAnimalDto("Bidu", "Cachorro", "Beagle", Cadastros.Entities.SexoAnimal.Macho, null, null, null, joao.Id)));
        Assert.Equal(HttpStatusCode.Forbidden, (await maria.GetAsync($"/api/animais/{outro.Id}/prontuario")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await maria.GetAsync($"/api/animais/{outro.Id}/vacinas")).StatusCode);
    }

    // ---------- REQ 12 ----------

    [Fact]
    public async Task Carteira_de_vacinacao_com_situacao_e_regras_de_data()
    {
        var (thor, _, _) = await CenarioAsync();
        var ana = await ClienteLogadoAsync("ana.vet@vetcare.local");
        var maria = await ClienteLogadoAsync("maria.tutor@vetcare.local");

        // Aplicação no futuro e próxima dose anterior à aplicação → 400
        Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostAsJsonAsync("/api/vacinas",
            new RegistrarVacinaDto(thor.Id, "V10", "L1", new DateOnly(2030, 2, 1), null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostAsJsonAsync("/api/vacinas",
            new RegistrarVacinaDto(thor.Id, "V10", "L1", new DateOnly(2029, 6, 1), new DateOnly(2029, 5, 1)))).StatusCode);

        // Dose antiga com próxima dose vencida → Atrasada
        var antiga = await LerAsync<VacinaDto>(await ana.PostAsJsonAsync("/api/vacinas",
            new RegistrarVacinaDto(thor.Id, "V10", "L1", new DateOnly(2029, 1, 1), new DateOnly(2029, 12, 1))));
        Assert.Equal(SituacaoVacina.Atrasada, antiga.Situacao);

        // Aplicar a dose seguinte resolve a pendência da anterior
        var nova = await LerAsync<VacinaDto>(await ana.PostAsJsonAsync("/api/vacinas",
            new RegistrarVacinaDto(thor.Id, "V10", "L2", new DateOnly(2030, 1, 5), new DateOnly(2031, 1, 5))));
        Assert.Equal(SituacaoVacina.EmDia, nova.Situacao);

        // Tutor vê a carteira do próprio animal (REQ 12)
        var carteira = await maria.GetFromJsonAsync<List<VacinaDto>>($"/api/animais/{thor.Id}/vacinas", Json);
        Assert.Equal(2, carteira!.Count);
        Assert.All(carteira, v => Assert.Equal(SituacaoVacina.EmDia, v.Situacao));
        Assert.Equal("L2", carteira[0].Lote); // mais recente primeiro

        // Tutor não registra vacina
        Assert.Equal(HttpStatusCode.Forbidden, (await maria.PostAsJsonAsync("/api/vacinas",
            new RegistrarVacinaDto(thor.Id, "Raiva", null, new DateOnly(2030, 1, 5), null))).StatusCode);
    }

    // ---------- REQ 13 ----------

    [Fact]
    public async Task Anexo_valida_tipo_e_conteudo_e_gera_url_assinada()
    {
        var (_, consulta, _) = await CenarioAsync();
        var ana = await ClienteLogadoAsync("ana.vet@vetcare.local");
        var maria = await ClienteLogadoAsync("maria.tutor@vetcare.local");
        var atendimento = await LerAsync<AtendimentoDto>(await ana.PostAsJsonAsync("/api/atendimentos", NovoAtendimento(consulta.Id)));

        static MultipartFormDataContent Arquivo(byte[] bytes, string tipo, string nome)
        {
            var conteudo = new ByteArrayContent(bytes);
            conteudo.Headers.ContentType = new MediaTypeHeaderValue(tipo);
            return new MultipartFormDataContent { { conteudo, "arquivo", nome } };
        }

        var pdf = "%PDF-1.4 exame"u8.ToArray();

        // Tipo não permitido e conteúdo que não bate com o tipo → 400
        Assert.Equal(HttpStatusCode.BadRequest,
            (await ana.PostAsync($"/api/atendimentos/{atendimento.Id}/anexos", Arquivo(pdf, "text/html", "x.html"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await ana.PostAsync($"/api/atendimentos/{atendimento.Id}/anexos", Arquivo("<script>"u8.ToArray(), "application/pdf", "falso.pdf"))).StatusCode);
        Assert.Empty(_factory.Arquivos.Caminhos);

        var ok = await ana.PostAsync($"/api/atendimentos/{atendimento.Id}/anexos", Arquivo(pdf, "application/pdf", "../../hemograma.pdf"));
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        var anexo = await LerAsync<AnexoDto>(ok);
        Assert.Equal("hemograma.pdf", anexo.NomeArquivo); // sem caminho
        Assert.DoesNotContain("hemograma", Assert.Single(_factory.Arquivos.Caminhos)); // o nome do usuário não vai para o storage

        // Tutor do animal abre o anexo por URL assinada; não pode enviar
        var url = await maria.GetFromJsonAsync<UrlAnexoDto>($"/api/atendimentos/{atendimento.Id}/anexos/{anexo.Id}/url", Json);
        Assert.StartsWith("https://storage.teste/", url!.Url);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await maria.PostAsync($"/api/atendimentos/{atendimento.Id}/anexos", Arquivo(pdf, "application/pdf", "a.pdf"))).StatusCode);
    }

    // ---------- REQ 16 (parte do Prontuário) — lembrete de vacina ----------

    [Fact]
    public async Task Lembrete_de_vacina_e_enviado_uma_unica_vez_dentro_da_antecedencia()
    {
        var (thor, _, _) = await CenarioAsync();
        var ana = await ClienteLogadoAsync("ana.vet@vetcare.local");

        // Antecedência configurada: 7 dias. Hoje = 07/01/2030.
        (await ana.PostAsJsonAsync("/api/vacinas", new RegistrarVacinaDto(thor.Id, "Raiva", "R1", new DateOnly(2029, 1, 8), new DateOnly(2030, 1, 10)))).EnsureSuccessStatusCode();
        (await ana.PostAsJsonAsync("/api/vacinas", new RegistrarVacinaDto(thor.Id, "Giárdia", "G1", new DateOnly(2029, 6, 1), new DateOnly(2030, 3, 1)))).EnsureSuccessStatusCode();

        using var escopo = _factory.Services.CreateScope();
        var processador = escopo.ServiceProvider.GetRequiredService<ILembreteVacinaProcessador>();

        Assert.Equal(1, await processador.ProcessarAsync()); // só a Raiva está dentro de 7 dias
        Assert.Equal(0, await processador.ProcessarAsync()); // não repete
    }
}

/// <summary>Regras puras do Prontuário.</summary>
public class ProntuarioRegrasTests
{
    [Theory]
    [InlineData("application/pdf", ".pdf")]
    [InlineData("image/jpeg", ".jpg")]
    [InlineData("IMAGE/PNG", ".png")]
    public void Tipos_permitidos(string tipo, string extensao) =>
        Assert.Equal(extensao, ProntuarioServiceAcesso.Extensao(tipo));

    [Theory]
    [InlineData("text/html")]
    [InlineData("application/x-msdownload")]
    public void Tipos_nao_permitidos(string tipo) => Assert.Null(ProntuarioServiceAcesso.Extensao(tipo));

    [Fact]
    public void Assinatura_precisa_bater_com_o_tipo()
    {
        Assert.True(ProntuarioServiceAcesso.Assinatura("application/pdf", "%PDF-1.7"u8.ToArray()));
        Assert.True(ProntuarioServiceAcesso.Assinatura("image/png", [0x89, 0x50, 0x4E, 0x47, 0x0D]));
        Assert.True(ProntuarioServiceAcesso.Assinatura("image/jpeg", [0xFF, 0xD8, 0xFF, 0xE0]));
        Assert.False(ProntuarioServiceAcesso.Assinatura("image/png", "%PDF"u8.ToArray()));
        Assert.False(ProntuarioServiceAcesso.Assinatura("application/pdf", []));
    }

    [Theory]
    [InlineData("../../etc/passwd", "passwd")]
    [InlineData(@"C:\\fotos\\exame.png", "exame.png")]
    [InlineData("   ", "anexo.pdf")]
    public void Nome_do_arquivo_nunca_carrega_caminho(string entrada, string esperado) =>
        Assert.Equal(esperado, ProntuarioServiceAcesso.Nome(entrada, ".pdf"));
}

/// <summary>Atalho para as regras internas do ProntuarioService (visíveis aos testes via InternalsVisibleTo).</summary>
internal static class ProntuarioServiceAcesso
{
    public static string? Extensao(string tipo) => Prontuario.Services.ProntuarioService.ExtensaoPermitida(tipo);
    public static bool Assinatura(string tipo, byte[] cabecalho) => Prontuario.Services.ProntuarioService.AssinaturaValida(tipo, cabecalho);
    public static string Nome(string nome, string ext) => Prontuario.Services.ProntuarioService.NomeSeguro(nome, ext);
}
