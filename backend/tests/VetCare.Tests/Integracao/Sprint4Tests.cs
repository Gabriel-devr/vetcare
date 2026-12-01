using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using VetCare.Agenda.DTOs;
using VetCare.Cadastros.DTOs;
using VetCare.Contas.DTOs;
using VetCare.Financeiro.DTOs;
using VetCare.Financeiro.Entities;
using VetCare.Notificacoes.Contracts;
using VetCare.Notificacoes.DTOs;
using VetCare.Notificacoes.Entities;
using VetCare.Notificacoes.Services;
using VetCare.Prontuario.DTOs;
using VetCare.Shared.Paginacao;
using VetCare.Shared.Tempo;

namespace VetCare.Tests.Integracao;

/// <summary>REQ 14 (pagamentos e despesas) e REQ 16 (notificações registradas).</summary>
public class Sprint4Tests : IAsyncLifetime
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

    /// <summary>Consulta de hoje (Thor com a Dra. Ana). Com <paramref name="realizada"/>, já tem atendimento registrado.</summary>
    private async Task<ConsultaDto> ConsultaAsync(bool realizada)
    {
        var recepcao = await ClienteLogadoAsync("recepcao@vetcare.local");
        var maria = await ClienteLogadoAsync("maria.tutor@vetcare.local");
        var thor = (await maria.GetFromJsonAsync<PaginaResultado<AnimalDto>>("/api/me/animais", Json))!.Itens.First(a => a.Nome == "Thor");
        var ana = (await recepcao.GetFromJsonAsync<List<VeterinarioDto>>("/api/veterinarios", Json))!.First(v => v.Email == "ana.vet@vetcare.local");
        var servico = (await recepcao.GetFromJsonAsync<List<ServicoDto>>("/api/servicos", Json))!.First(s => s.Nome == "Consulta clínica");

        var consulta = await LerAsync<ConsultaDto>(await recepcao.PostAsJsonAsync("/api/consultas",
            new AgendarConsultaDto(thor.Id, ana.Id, servico.Id, new DateTime(2030, 1, 7, 10, 0, 0))));

        if (realizada)
        {
            var vet = await ClienteLogadoAsync("ana.vet@vetcare.local");
            (await vet.PostAsJsonAsync("/api/atendimentos",
                new RegistrarAtendimentoDto(consulta.Id, "Coceira", "Dermatite", null, null, null, null, null))).EnsureSuccessStatusCode();
        }
        return consulta;
    }

    // ---------- REQ 14 — pagamentos ----------

    [Fact]
    public async Task Pagamento_usa_preco_do_servico_so_uma_vez_e_o_estorno_libera_nova_cobranca()
    {
        var consulta = await ConsultaAsync(realizada: true);
        var recepcao = await ClienteLogadoAsync("recepcao@vetcare.local");
        var admin = await ClienteLogadoAsync("admin@vetcare.local");

        var pendentes = await recepcao.GetFromJsonAsync<PaginaResultado<PendentePagamentoDto>>("/api/pagamentos/pendentes", Json);
        var pendente = Assert.Single(pendentes!.Itens);
        Assert.Equal(150m, pendente.ValorSugerido);

        var resp = await recepcao.PostAsJsonAsync("/api/pagamentos", new RegistrarPagamentoDto(consulta.Id, null, FormaPagamento.Pix));
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        var pagamento = await LerAsync<PagamentoDto>(resp);
        Assert.Equal(150m, pagamento.Valor);
        Assert.Equal(StatusPagamento.Confirmado, pagamento.Status);
        Assert.Equal("Thor", pagamento.AnimalNome);

        // Já saiu da lista de pendentes
        Assert.Empty((await recepcao.GetFromJsonAsync<PaginaResultado<PendentePagamentoDto>>("/api/pagamentos/pendentes", Json))!.Itens);

        // Só um pagamento confirmado por consulta → 409
        Assert.Equal(HttpStatusCode.Conflict,
            (await recepcao.PostAsJsonAsync("/api/pagamentos", new RegistrarPagamentoDto(consulta.Id, 150m, FormaPagamento.Dinheiro))).StatusCode);

        // Recepcionista não estorna; Admin estorna com motivo
        var estorno = new EstornarPagamentoDto("Cobrado em duplicidade");
        Assert.Equal(HttpStatusCode.Forbidden, (await recepcao.PatchAsJsonAsync($"/api/pagamentos/{pagamento.Id}/estornar", estorno)).StatusCode);
        var estornado = await LerAsync<PagamentoDto>(await admin.PatchAsJsonAsync($"/api/pagamentos/{pagamento.Id}/estornar", estorno));
        Assert.Equal(StatusPagamento.Estornado, estornado.Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PatchAsJsonAsync($"/api/pagamentos/{pagamento.Id}/estornar", estorno)).StatusCode);

        // Depois do estorno dá para cobrar de novo (valor diferente, outra forma)
        var novo = await recepcao.PostAsJsonAsync("/api/pagamentos", new RegistrarPagamentoDto(consulta.Id, 120.5m, FormaPagamento.CartaoDebito));
        Assert.Equal(HttpStatusCode.Created, novo.StatusCode);

        var confirmados = await recepcao.GetFromJsonAsync<PaginaResultado<PagamentoDto>>("/api/pagamentos?status=Confirmado", Json);
        Assert.Equal(120.5m, Assert.Single(confirmados!.Itens).Valor);
    }

    [Fact]
    public async Task Consulta_cancelada_e_perfis_sem_acesso_nao_mexem_em_pagamentos()
    {
        var consulta = await ConsultaAsync(realizada: false);
        var recepcao = await ClienteLogadoAsync("recepcao@vetcare.local");
        var ana = await ClienteLogadoAsync("ana.vet@vetcare.local");
        var maria = await ClienteLogadoAsync("maria.tutor@vetcare.local");

        Assert.Equal(HttpStatusCode.Forbidden, (await ana.GetAsync("/api/pagamentos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await maria.GetAsync("/api/pagamentos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await ana.PostAsJsonAsync("/api/pagamentos", new RegistrarPagamentoDto(consulta.Id, 50m, FormaPagamento.Pix))).StatusCode);

        // Valor inválido e forma ausente → 400
        Assert.Equal(HttpStatusCode.BadRequest,
            (await recepcao.PostAsJsonAsync("/api/pagamentos", new { consultaId = consulta.Id, valor = -5 })).StatusCode);

        (await recepcao.PatchAsJsonAsync($"/api/consultas/{consulta.Id}/cancelar", new CancelarConsultaDto("Tutor desistiu"))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest,
            (await recepcao.PostAsJsonAsync("/api/pagamentos", new RegistrarPagamentoDto(consulta.Id, 150m, FormaPagamento.Pix))).StatusCode);
    }

    // ---------- REQ 14 — despesas ----------

    [Fact]
    public async Task Admin_gerencia_despesas_e_recepcionista_nao_acessa()
    {
        var admin = await ClienteLogadoAsync("admin@vetcare.local");
        var recepcao = await ClienteLogadoAsync("recepcao@vetcare.local");

        var criada = await admin.PostAsJsonAsync("/api/despesas",
            new SalvarDespesaDto("Compra de vacinas", CategoriaDespesa.Medicamentos, 480.90m, new DateOnly(2030, 1, 3)));
        Assert.Equal(HttpStatusCode.Created, criada.StatusCode);
        var despesa = await LerAsync<DespesaDto>(criada);
        await admin.PostAsJsonAsync("/api/despesas", new SalvarDespesaDto("Aluguel de janeiro", CategoriaDespesa.Aluguel, 2500m, new DateOnly(2030, 1, 5)));

        // Data futura e valor zero → 400
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/despesas",
            new SalvarDespesaDto("Futura", CategoriaDespesa.Outros, 10m, new DateOnly(2030, 2, 1)))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/despesas",
            new SalvarDespesaDto("Zerada", CategoriaDespesa.Outros, 0m, new DateOnly(2030, 1, 3)))).StatusCode);

        var filtradas = await admin.GetFromJsonAsync<PaginaResultado<DespesaDto>>("/api/despesas?categoria=Aluguel", Json);
        Assert.Equal("Aluguel de janeiro", Assert.Single(filtradas!.Itens).Descricao);

        var atualizada = await LerAsync<DespesaDto>(await admin.PutAsJsonAsync($"/api/despesas/{despesa.Id}",
            new SalvarDespesaDto("Compra de vacinas V10", CategoriaDespesa.Medicamentos, 500m, new DateOnly(2030, 1, 3))));
        Assert.Equal(500m, atualizada.Valor);

        // A alteração entra na auditoria
        var auditoria = await admin.GetFromJsonAsync<PaginaResultado<System.Text.Json.Nodes.JsonObject>>("/api/auditoria?entidade=Despesa", Json);
        Assert.NotEmpty(auditoria!.Itens);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/despesas/{despesa.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/despesas/{despesa.Id}")).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await recepcao.GetAsync("/api/despesas")).StatusCode);
    }

    // ---------- REQ 16 — notificações ----------

    [Fact]
    public async Task Confirmacao_de_agendamento_fica_registrada_e_tutor_sem_email_e_ignorado()
    {
        await ConsultaAsync(realizada: false); // Maria tem e-mail → confirmação enviada
        var recepcao = await ClienteLogadoAsync("recepcao@vetcare.local");
        var admin = await ClienteLogadoAsync("admin@vetcare.local");

        var semEmail = await LerAsync<TutorDto>(await recepcao.PostAsJsonAsync("/api/tutores",
            new SalvarTutorDto("Sem Email", "111.444.777-35", "(71) 98888-7777", null, null)));
        var animal = await LerAsync<AnimalDto>(await recepcao.PostAsJsonAsync("/api/animais",
            new SalvarAnimalDto("Bidu", "Cachorro", null, Cadastros.Entities.SexoAnimal.Macho, null, null, null, semEmail.Id)));
        var ana = (await recepcao.GetFromJsonAsync<List<VeterinarioDto>>("/api/veterinarios", Json))!.First(v => v.Email == "ana.vet@vetcare.local");
        var servico = (await recepcao.GetFromJsonAsync<List<ServicoDto>>("/api/servicos", Json))!.First(s => s.Nome == "Vacinação");
        (await recepcao.PostAsJsonAsync("/api/consultas",
            new AgendarConsultaDto(animal.Id, ana.Id, servico.Id, new DateTime(2030, 1, 8, 9, 0, 0)))).EnsureSuccessStatusCode();

        var lista = await admin.GetFromJsonAsync<PaginaResultado<NotificacaoDto>>("/api/notificacoes?tipo=Confirmacao", Json);
        Assert.Equal(2, lista!.Total);
        Assert.Contains(lista.Itens, n => n.Status == StatusNotificacao.Enviada && n.Destinatario == "maria.tutor@vetcare.local" && n.DataEnvio is not null);
        var ignorada = Assert.Single(lista.Itens, n => n.Status == StatusNotificacao.Ignorada);
        Assert.Equal(semEmail.Id, ignorada.TutorId);
        Assert.Null(ignorada.DataEnvio);

        // Só o Admin consulta o histórico
        Assert.Equal(HttpStatusCode.Forbidden, (await recepcao.GetAsync("/api/notificacoes")).StatusCode);
    }
}

/// <summary>Falha no servidor de e-mail: vira status "Falhou", sem exceção para quem chamou.</summary>
public class NotificacaoFalhaTests
{
    private sealed class BancoTeste(DbContextOptions<BancoTeste> o) : DbContext(o)
    {
        protected override void OnModelCreating(ModelBuilder b) =>
            b.ApplyConfigurationsFromAssembly(typeof(Notificacoes.NotificacoesModule).Assembly);
    }

    private sealed class TransporteQueFalha : IEmailTransporte
    {
        public Task EnviarAsync(MensagemEmail mensagem, CancellationToken ct = default) =>
            throw new InvalidOperationException("SMTP fora do ar (segredo-interno)");
    }

    private static ConfirmacaoConsultaDto Dados(string? email, bool aceita) =>
        new(Guid.NewGuid(), Guid.NewGuid(), email, aceita, "Maria", "Thor", "Dra. Ana", "Consulta", new DateTime(2030, 1, 8, 10, 0, 0));

    private static (NotificacaoService Servico, BancoTeste Db) Criar(IEmailTransporte transporte)
    {
        var db = new BancoTeste(new DbContextOptionsBuilder<BancoTeste>().UseInMemoryDatabase($"n-{Guid.NewGuid()}").Options);
        var relogio = new RelogioClinica(new RelogioFixo(), TimeZoneInfo.Utc);
        return (new NotificacaoService(db, transporte, relogio, Microsoft.Extensions.Logging.Abstractions.NullLogger<NotificacaoService>.Instance), db);
    }

    [Fact]
    public async Task Falha_de_envio_e_registrada_sem_vazar_detalhe_interno()
    {
        var (servico, db) = Criar(new TransporteQueFalha());

        var resultado = await servico.EnviarConfirmacaoConsultaAsync(Dados("maria@email.com", true));

        Assert.Equal(ResultadoNotificacao.Falhou, resultado);
        var registro = await db.Set<Notificacao>().SingleAsync();
        Assert.Equal(StatusNotificacao.Falhou, registro.Status);
        Assert.Null(registro.DataEnvio);
        Assert.DoesNotContain("segredo-interno", registro.Detalhe);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("maria@email.com", false)]
    public async Task Sem_email_ou_sem_aceite_nao_tenta_enviar(string? email, bool aceita)
    {
        var (servico, db) = Criar(new TransporteQueFalha()); // se tentasse enviar, falharia

        var resultado = await servico.EnviarConfirmacaoConsultaAsync(Dados(email, aceita));

        Assert.Equal(ResultadoNotificacao.Ignorada, resultado);
        Assert.Equal(StatusNotificacao.Ignorada, (await db.Set<Notificacao>().SingleAsync()).Status);
    }
}
