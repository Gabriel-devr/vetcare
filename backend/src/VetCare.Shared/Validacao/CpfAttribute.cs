using System.ComponentModel.DataAnnotations;

namespace VetCare.Shared.Validacao;

/// <summary>Valida CPF (com ou sem máscara) pelos dígitos verificadores.</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class CpfAttribute() : ValidationAttribute("CPF inválido.")
{
    public override bool IsValid(object? value) =>
        value is null || (value is string s && Cpf.EhValido(s));
}

public static class Cpf
{
    /// <summary>Remove máscara e devolve só os 11 dígitos.</summary>
    public static string Normalizar(string cpf) => new(cpf.Where(char.IsDigit).ToArray());

    public static bool EhValido(string cpf)
    {
        var d = Normalizar(cpf);
        if (d.Length != 11 || d.Distinct().Count() == 1) return false;

        int Digito(int tamanho)
        {
            var soma = 0;
            for (var i = 0; i < tamanho; i++) soma += (d[i] - '0') * (tamanho + 1 - i);
            var resto = soma % 11;
            return resto < 2 ? 0 : 11 - resto;
        }

        return Digito(9) == d[9] - '0' && Digito(10) == d[10] - '0';
    }
}
