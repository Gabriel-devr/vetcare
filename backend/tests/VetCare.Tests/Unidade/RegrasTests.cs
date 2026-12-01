using VetCare.Agenda.Services;
using VetCare.Cadastros.Services;
using VetCare.Shared.Validacao;

namespace VetCare.Tests.Unidade;

public class CpfTests
{
    [Theory]
    [InlineData("529.982.247-25")]
    [InlineData("52998224725")]
    [InlineData("111.444.777-35")]
    public void Cpf_valido(string cpf) => Assert.True(Cpf.EhValido(cpf));

    [Theory]
    [InlineData("529.982.247-26")] // dígito errado
    [InlineData("111.111.111-11")] // todos iguais
    [InlineData("1234")]
    [InlineData("")]
    public void Cpf_invalido(string cpf) => Assert.False(Cpf.EhValido(cpf));
}

public class ExpedienteTests
{
    private static readonly TimeOnly Abre = new(8, 0);
    private static readonly TimeOnly Fecha = new(18, 0);

    [Fact]
    public void Consulta_dentro_do_expediente()
    {
        var inicio = new DateTime(2030, 1, 7, 17, 30, 0);
        Assert.True(AgendaService.DentroDoExpediente(inicio, inicio.AddMinutes(30), Abre, Fecha));
    }

    [Fact]
    public void Consulta_antes_da_abertura()
    {
        var inicio = new DateTime(2030, 1, 7, 7, 45, 0);
        Assert.False(AgendaService.DentroDoExpediente(inicio, inicio.AddMinutes(30), Abre, Fecha));
    }

    [Fact]
    public void Consulta_que_termina_depois_do_fechamento()
    {
        var inicio = new DateTime(2030, 1, 7, 17, 45, 0);
        Assert.False(AgendaService.DentroDoExpediente(inicio, inicio.AddMinutes(30), Abre, Fecha));
    }
}

public class HorariosLivresTests
{
    private static readonly DateOnly Dia = new(2030, 1, 7);

    [Fact]
    public void Gera_horarios_com_passo_igual_a_duracao_do_servico()
    {
        var livres = AgendaService.CalcularHorariosLivres(Dia, new(8, 0), new(10, 0), 30, [], agora: Dia.ToDateTime(new(0, 0)));

        Assert.Equal(4, livres.Count);
        Assert.Equal(Dia.ToDateTime(new(8, 0)), livres[0].Inicio);
        Assert.Equal(Dia.ToDateTime(new(10, 0)), livres[^1].Fim);
    }

    [Fact]
    public void Remove_horarios_que_se_sobrepoem_a_consultas_agendadas()
    {
        // Consulta de 60 min às 08:30 ocupa os horários 08:30 e 09:00.
        var ocupados = new List<(DateTime, DateTime)> { (Dia.ToDateTime(new(8, 30)), Dia.ToDateTime(new(9, 30))) };

        var livres = AgendaService.CalcularHorariosLivres(Dia, new(8, 0), new(10, 0), 30, ocupados, agora: Dia.ToDateTime(new(0, 0)));

        Assert.Equal([new TimeOnly(8, 0), new TimeOnly(9, 30)], livres.Select(h => TimeOnly.FromDateTime(h.Inicio)));
    }

    [Fact]
    public void Nao_oferece_horarios_que_ja_passaram()
    {
        var livres = AgendaService.CalcularHorariosLivres(Dia, new(8, 0), new(10, 0), 30, [], agora: Dia.ToDateTime(new(9, 10)));

        Assert.Equal([new TimeOnly(9, 30)], livres.Select(h => TimeOnly.FromDateTime(h.Inicio)));
    }
}

public class CrmvTests
{
    [Theory]
    [InlineData("CRMV-BA 12345", "CRMV-BA 12345")]
    [InlineData("  crmv-ba   12345 ", "CRMV-BA 12345")]
    [InlineData("crmv-sp\t999", "CRMV-SP 999")]
    public void Normaliza_espacos_e_maiusculas(string entrada, string esperado) =>
        Assert.Equal(esperado, VeterinarioService.NormalizarCrmv(entrada));
}
