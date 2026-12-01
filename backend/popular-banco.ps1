# Popula o banco do VetCare com dados de demonstração, usando a própria API (com todas as validações).
# Uso (API rodando em outro terminal):  powershell -ExecutionPolicy Bypass -File .\popular-banco.ps1
param(
    [string]$Api = "http://localhost:5171",
    [string]$Senha = "VetCare2026Demo"
)
$ErrorActionPreference = "Stop"

function Chamar($metodo, $rota, $token, $corpo = $null) {
    $h = @{}
    if ($token) { $h["Authorization"] = "Bearer $token" }
    $p = @{ Method = $metodo; Uri = "$Api$rota"; Headers = $h; ContentType = "application/json; charset=utf-8" }
    if ($null -ne $corpo) { $p["Body"] = [Text.Encoding]::UTF8.GetBytes(($corpo | ConvertTo-Json -Depth 6)) }
    Invoke-RestMethod @p
}
function Entrar($email) { (Chamar "POST" "/api/auth/login" $null @{ email = $email; senha = $Senha }).token }
function Cpf($base9) {
    $d = $base9.ToCharArray() | ForEach-Object { [int]::Parse($_) }
    foreach ($n in 10, 11) {
        $s = 0; for ($i = 0; $i -lt $n - 1; $i++) { $s += $d[$i] * ($n - $i) }
        $r = ($s * 10) % 11; if ($r -eq 10) { $r = 0 }; $d += $r
    }
    -join $d
}
function Tentar($rotulo, [scriptblock]$bloco) {
    try { & $bloco } catch { Write-Host "  (pulou) $rotulo : $($_.Exception.Message)" -ForegroundColor Yellow; $null }
}

Write-Host "Entrando..."
$adm = Entrar "admin@vetcare.local"
$rec = Entrar "recepcao@vetcare.local"
$vets = @{
    "ana.vet@vetcare.local"    = Entrar "ana.vet@vetcare.local"
    "carlos.vet@vetcare.local" = Entrar "carlos.vet@vetcare.local"
}

# ---------- Tutores e animais ----------
$tutores = @(
    @{ n = "João Pereira";   c = "111222333"; t = "(71) 98888-1001"; e = "joao.pereira@exemplo.com";  a = @(@("Rex","Cachorro","Pastor Alemão","Macho",32.0), @("Nina","Gato","Siamês","Femea",3.8)) },
    @{ n = "Fernanda Costa"; c = "222333444"; t = "(71) 98888-1002"; e = "fernanda.costa@exemplo.com"; a = @(@("Bolinha","Cachorro","Poodle","Macho",6.5)) },
    @{ n = "Ricardo Santos"; c = "333444555"; t = "(71) 98888-1003"; e = $null; a = @(@("Luna","Cachorro","Golden Retriever","Femea",27.0), @("Mel","Cachorro","SRD","Femea",12.3)) },
    @{ n = "Patrícia Lima";  c = "444555666"; t = "(71) 98888-1004"; e = "patricia.lima@exemplo.com"; a = @(@("Mimi","Gato","Persa","Femea",4.1), @("Tom","Gato","SRD","Macho",5.0)) },
    @{ n = "Carlos Almeida"; c = "555666777"; t = "(71) 98888-1005"; e = $null; a = @(@("Pipoca","Coelho","Mini Lop","NaoInformado",1.8)) }
)
$animais = @()
Write-Host "Criando tutores e animais..."
foreach ($t in $tutores) {
    $corpo = @{ nome = $t.n; cpf = (Cpf $t.c); telefone = $t.t; aceitaEmails = $true }
    if ($t.e) { $corpo.email = $t.e }
    $tut = Tentar "tutor $($t.n)" { Chamar "POST" "/api/tutores" $rec $corpo }
    if (-not $tut) { Write-Host "Tutor $($t.n) já existe ou falhou; se rodou antes, o banco já está populado." -ForegroundColor Yellow; continue }
    foreach ($a in $t.a) {
        $an = Chamar "POST" "/api/animais" $rec @{ nome = $a[0]; especie = $a[1]; raca = $a[2]; sexo = $a[3]; peso = $a[4]; tutorId = $tut.id }
        $animais += $an
    }
}
Write-Host "  $($animais.Count) animais criados."
if ($animais.Count -eq 0) { Write-Host "Nada novo para criar. Fim."; exit }

# ---------- Consultas ----------
$veterinarios = Chamar "GET" "/api/veterinarios" $rec
$servicos = Chamar "GET" "/api/servicos" $rec
$consulta = $servicos | Where-Object { $_.nome -eq "Consulta clínica" } | Select-Object -First 1
$vacina   = $servicos | Where-Object { $_.nome -eq "Vacinação" } | Select-Object -First 1
$agora = Get-Date

Write-Host "Agendando consultas..."
$agendadas = @()
$i = 0
foreach ($dia in 0..3) {
    $data = (Get-Date).Date.AddDays($dia).ToString("yyyy-MM-dd")
    foreach ($v in $veterinarios) {
        foreach ($servico in @($consulta, $vacina)) {
            $livres = Tentar "horários" { Chamar "GET" "/api/consultas/horarios-disponiveis?veterinarioId=$($v.id)&data=$data&servicoId=$($servico.id)" $rec }
            $livre = $livres | Where-Object { [datetime]$_.inicio -gt $agora.AddMinutes(10) } | Select-Object -First 1
            if (-not $livre) { continue }
            $animal = $animais[$i % $animais.Count]; $i++
            $c = Tentar "consulta" { Chamar "POST" "/api/consultas" $rec @{ animalId = $animal.id; veterinarioId = $v.id; servicoId = $servico.id; dataHora = $livre.inicio } }
            if ($c) { $agendadas += $c }
        }
    }
}
Write-Host "  $($agendadas.Count) consultas agendadas."

# ---------- Atendimentos, vacinas e pagamentos (consultas clínicas dos primeiros dias) ----------
$queixas = @(
    @("Apatia e falta de apetite há 2 dias", "Gastrite leve", "Dipirona", "1 comprimido", "2x ao dia", "5 dias"),
    @("Coceira intensa e perda de pelos", "Dermatite alérgica", "Prednisolona", "0,5 mg/kg", "1x ao dia", "7 dias"),
    @("Vômito e diarreia", "Gastroenterite", "Metronidazol", "15 mg/kg", "2x ao dia", "5 dias"),
    @("Check-up anual", "Saudável", $null, $null, $null, $null)
)
$emails = @{}
foreach ($v in $veterinarios) { $emails[$v.id] = $v.email }
$atendidas = @()
$q = 0
foreach ($c in ($agendadas | Where-Object { $_.servicoId -eq $consulta.id } | Select-Object -First 6)) {
    $tokenVet = $vets[$emails[$c.veterinarioId]]
    if (-not $tokenVet) { continue }
    $x = $queixas[$q % $queixas.Count]; $q++
    $corpo = @{ consultaId = $c.id; queixa = $x[0]; diagnostico = $x[1]; procedimentos = "Exame clínico completo"; temperatura = 38.4 }
    if ($x[2]) { $corpo.prescricoes = @(@{ medicamento = $x[2]; dose = $x[3]; frequencia = $x[4]; duracao = $x[5] }) }
    $at = Tentar "atendimento" { Chamar "POST" "/api/atendimentos" $tokenVet $corpo }
    if ($at) { $atendidas += $c }
}
Write-Host "  $($atendidas.Count) atendimentos registrados."

foreach ($c in ($agendadas | Where-Object { $_.servicoId -eq $vacina.id } | Select-Object -First 3)) {
    $tokenVet = $vets[$emails[$c.veterinarioId]]
    if (-not $tokenVet) { continue }
    $hoje = (Get-Date).ToString("yyyy-MM-dd")
    Tentar "vacina" { Chamar "POST" "/api/vacinas" $tokenVet @{ animalId = $c.animalId; tipo = "V10 (polivalente)"; lote = "LT2026A"; dataAplicacao = $hoje; proximaDose = (Get-Date).AddYears(1).ToString("yyyy-MM-dd") } } | Out-Null
}

$formas = @("Pix", "Dinheiro", "CartaoCredito", "CartaoDebito")
$f = 0
foreach ($c in ($atendidas | Select-Object -First 4)) {
    Tentar "pagamento" { Chamar "POST" "/api/pagamentos" $rec @{ consultaId = $c.id; forma = $formas[$f % 4] } } | Out-Null
    $f++
}
Write-Host "  $f pagamentos registrados (os demais ficam em 'A receber')."

# ---------- Despesas (últimos meses) ----------
Write-Host "Registrando despesas..."
$despesas = @(
    @("Compra de vacinas V10", "Medicamentos", 640.00, 5), @("Material de curativo", "Insumos", 180.50, 12),
    @("Aluguel da clínica", "Aluguel", 2800.00, 20), @("Salários da equipe", "Salarios", 6500.00, 25),
    @("Manutenção do autoclave", "Equipamentos", 420.00, 40), @("Aluguel da clínica", "Aluguel", 2800.00, 50),
    @("Energia e internet", "Servicos", 390.90, 55), @("Compra de antibióticos", "Medicamentos", 870.00, 70),
    @("Salários da equipe", "Salarios", 6500.00, 85), @("Luvas e seringas", "Insumos", 215.30, 95),
    @("Aluguel da clínica", "Aluguel", 2800.00, 110), @("Impostos do mês", "Impostos", 950.00, 125)
)
foreach ($d in $despesas) {
    Tentar "despesa $($d[0])" { Chamar "POST" "/api/despesas" $adm @{ descricao = $d[0]; categoria = $d[1]; valor = $d[2]; data = (Get-Date).AddDays(-$d[3]).ToString("yyyy-MM-dd") } } | Out-Null
}
Write-Host "Pronto! Dados de demonstração criados." -ForegroundColor Green
