using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using VetCare.Agenda.DTOs;
using VetCare.Cadastros.DTOs;
using VetCare.Contas.DTOs;
using VetCare.Financeiro.DTOs;
using VetCare.Financeiro.Entities;
using VetCare.Prontuario.DTOs;
using VetCare.Relatorios.DTOs;
using VetCare.Shared.Paginacao;

namespace VetCare.Tests.Integracao;

/// <summary>REQ 15 (dashboard financeiro) e REQ 17 (relatórios). Relógio fixo: 07/01/2030.</summary>
public class Sprint5Tests : IAsyncLifetime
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

    /// <summary>Consulta de hoje (Thor com a Dra. Ana, "Consulta clínica" = R$ 150) já realizada.</summary>
    private async Task<ConsultaDto> ConsultaRealizadaAsync()
    {
        var recepcao = await ClienteLogadoAsync("recepcao@vetcare.local");
        var maria = await ClienteLogadoAsync("maria.tutor@vetcare.local");
        var thor = (await maria.GetFromJsonAsync<PaginaResultado<AnimalDto>>("/api/me/animais", Json))!.Itens.First(a => a.Nome == "Thor");
        var ana = (await recepcao.GetFromJsonAsync<List<VeterinarioDto>>("/api/veterinarios", Json))!.First(v => v.Email == "ana.vet@vetcare.local");
        var servico = (await recepcao.GetFromJsonAsync<List<ServicoDto>>("/api/servicos", Json))!.First(s => s.Nome == "Consulta clínica");

        var consulta = await LerAsync<ConsultaDto>(await recepcao.PostAsJsonAsync("/api/consultas",
            new AgendarConsultaDto(thor.Id, ana.Id, servico.Id, new DateTime(2030, 1, 7, 10, 0, 0))));

        var vet = await ClienteLogadoAsync("ana.vet@vetcare.local");
        (await vet.PostAsJsonAsync("/api/atendimentos",
            new RegistrarAtendimentoDto(consulta.Id, "Coceira", "Dermatite", null, null, null, null, null))).EnsureSuccessStatusCode();
        return consulta;
    }

    [Fact]
    public async Task Dashboard_soma_receita_e_despesa_do_periodo_e_mostra_o_que_falta_receber()
    {
        var consulta = await ConsultaRealizadaAsync();
        var recepcao = await ClienteLogadoAsync("recepcao@vetcare.local");
        var admin = await ClienteLogadoAsync("admin@vetcare.local");

        // Antes do pagamento: a consulta aparece como "a receber"
        var antes = await LerAsync<DashboardFinanceiroDto>(await admin.GetAsync("/api/relatorios/dashboard?de=2030-01-01&ate=2030-01-31"));
        Assert.Equal(1, antes.ConsultasRealizadas);
        Assert.Equal(1, antes.ConsultasAReceber);
        Assert.Equal(150m, antes.ValorAReceber);
        Assert.Equal(0m, antes.Receita);

        (await recepcao.PostAsJsonAsync("/api/pagamentos", new RegistrarPagamentoDto(consulta.Id, null, FormaPagamento.Pix))).EnsureSuccessStatusCode();
        (await admin.PostAsJsonAsync("/api/despesas",
            new SalvarDespesaDto("Compra de vacinas", CategoriaDespesa.Medicamentos, 40m, new DateOnly(2030, 1, 3)))).EnsureSuccessStatusCode();
        (await admin.PostAsJsonAsync("/api/despesas",
            new SalvarDespesaDto("Dezembro", CategoriaDespesa.Aluguel, 25m, new DateOnly(2029, 12, 20)))).EnsureSuccessStatusCode();

        // Padrão: últimos 6 meses até hoje (ago/2029 a jan/2030), todos os meses na série
        var d = await LerAsync<DashboardFinanceiroDto>(await admin.GetAsync("/api/relatorios/dashboard"));
        Assert.Equal(6, d.Mensal.Count);
        Assert.Equal("2029-08", d.Mensal[0].Mes);
        Assert.Equal("2030-01", d.Mensal[^1].Mes);
        Assert.Equal(150m, d.Receita);
        Assert.Equal(65m, d.Despesas);
        Assert.Equal(85m, d.Saldo);
        Assert.Equal(150m, d.Mensal[^1].Receita);
        Assert.Equal(25m, d.Mensal[^2].Despesa);
        Assert.Equal(0, d.ConsultasAReceber);
        Assert.Equal("Pix", Assert.Single(d.ReceitaPorForma).Rotulo);
        Assert.Contains(d.DespesaPorCategoria, c => c.Rotulo == "Medicamentos" && c.Valor == 40m);

        // Pagamento estornado deixa de contar como receita e a consulta volta a ficar "a receber"
        var pagamento = (await admin.GetFromJsonAsync<PaginaResultado<PagamentoDto>>("/api/pagamentos", Json))!.Itens.Single();
        (await admin.PatchAsJsonAsync($"/api/pagamentos/{pagamento.Id}/estornar", new EstornarPagamentoDto("Erro de valor"))).EnsureSuccessStatusCode();
        var depois = await LerAsync<DashboardFinanceiroDto>(await admin.GetAsync("/api/relatorios/dashboard?de=2030-01-01&ate=2030-01-31"));
        Assert.Equal(0m, depois.Receita);
        Assert.Equal(1, depois.ConsultasAReceber);
    }

    [Fact]
    public async Task Relatorios_so_para_admin()
    {
        foreach (var email in new[] { "recepcao@vetcare.local", "ana.vet@vetcare.local", "maria.tutor@vetcare.local" })
        {
            var cliente = await ClienteLogadoAsync(email);
            foreach (var rota in new[] { "dashboard", "consultas", "consultas/csv", "financeiro", "financeiro/csv" })
                Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync($"/api/relatorios/{rota}")).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("/api/relatorios/dashboard")).StatusCode);
    }

    [Fact]
    public async Task Periodo_invalido_retorna_400()
    {
        var admin = await ClienteLogadoAsync("admin@vetcare.local");
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/relatorios/consultas?de=2030-02-01&ate=2030-01-01")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/relatorios/financeiro?de=2020-01-01&ate=2030-01-01")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/relatorios/dashboard?de=2020-01-01")).StatusCode);
    }

    [Fact]
    public async Task Relatorio_de_consultas_agrupa_por_status_veterinario_e_servico()
    {
        await ConsultaRealizadaAsync();
        var admin = await ClienteLogadoAsync("admin@vetcare.local");

        var r = await LerAsync<RelatorioConsultasDto>(await admin.GetAsync("/api/relatorios/consultas")); // mês atual
        Assert.Equal(1, r.Total);
        Assert.Equal(("Realizada", 1), (r.PorStatus.Single().Rotulo, r.PorStatus.Single().Quantidade));
        Assert.Equal(1, r.PorVeterinario.Single().Quantidade);
        Assert.Equal("Consulta clínica", r.PorServico.Single().Rotulo);

        var vazio = await LerAsync<RelatorioConsultasDto>(await admin.GetAsync("/api/relatorios/consultas?de=2029-01-01&ate=2029-01-31"));
        Assert.Equal(0, vazio.Total);
        Assert.Empty(vazio.PorStatus);
    }

    [Fact]
    public async Task Relatorio_financeiro_lista_entradas_e_saidas_e_exporta_csv_seguro()
    {
        var consulta = await ConsultaRealizadaAsync();
        var recepcao = await ClienteLogadoAsync("recepcao@vetcare.local");
        var admin = await ClienteLogadoAsync("admin@vetcare.local");
        (await recepcao.PostAsJsonAsync("/api/pagamentos", new RegistrarPagamentoDto(consulta.Id, 150m, FormaPagamento.CartaoDebito))).EnsureSuccessStatusCode();
        // Texto malicioso que a planilha executaria como fórmula
        (await admin.PostAsJsonAsync("/api/despesas",
            new SalvarDespesaDto("=HYPERLINK(\"http://x\")", CategoriaDespesa.Outros, 20m, new DateOnly(2030, 1, 2)))).EnsureSuccessStatusCode();

        var r = await LerAsync<RelatorioFinanceiroDto>(await admin.GetAsync("/api/relatorios/financeiro"));
        Assert.Equal(150m, r.TotalEntradas);
        Assert.Equal(20m, r.TotalSaidas);
        Assert.Equal(130m, r.Saldo);
        Assert.Equal(2, r.Movimentos.Count);
        Assert.Contains(r.Movimentos, m => m.Tipo == "Entrada" && m.Detalhe == "Cartão de débito");

        var csv = await admin.GetAsync("/api/relatorios/financeiro/csv");
        Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
        Assert.Equal("text/csv", csv.Content.Headers.ContentType!.MediaType);
        Assert.EndsWith(".csv", csv.Content.Headers.ContentDisposition!.FileName!.Trim('"'));
        var bytes = await csv.Content.ReadAsByteArrayAsync();
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
        var texto = System.Text.Encoding.UTF8.GetString(bytes);
        Assert.Contains("Data;Tipo;Descrição", texto);
        Assert.Contains("150,00", texto);
        Assert.Contains("\"'=HYPERLINK(\"\"http://x\"\")\"", texto); // neutralizado e escapado
        Assert.DoesNotContain(";=HYPERLINK", texto);

        var csvConsultas = await admin.GetAsync("/api/relatorios/consultas/csv");
        Assert.Equal(HttpStatusCode.OK, csvConsultas.StatusCode);
    }
}
