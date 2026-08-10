# Sentinela Master Health

Protótipo de um sistema interno para monitoramento da saúde de computadores Windows.

`Sentinela Master Health` é o nome do sistema completo. Os componentes técnicos
mantêm nomes curtos e estáveis para facilitar desenvolvimento, instalação e suporte.

## Estrutura atual

- `Sentinela.Agent`: programa instalado nos computadores monitorados; coleta informações locais e envia um heartbeat HTTP a cada 5 segundos.
- `Sentinela.Server`: servidor central; recebe os heartbeats, lista os dispositivos conhecidos e identifica perda de comunicação após 15 segundos.
- `Sentinela.Technician`: aplicativo de bandeja dos computadores da equipe de TI; exibe incidentes sobre as outras janelas.

No Windows, o serviço do Agent é apresentado como `Sentinela Master Health Agent`.
O servidor também pode ser instalado como o Serviço do Windows
`Sentinela Master Health Server`, com inicialização automática atrasada e
reinício automático em caso de falha.

O pacote distribuído pelo servidor contém scripts PowerShell para instalar ou
remover o Agent como Serviço do Windows. Quando instalado, ele inicia
automaticamente e registra logs diários em
`C:\ProgramData\Sentinela Master Health\Logs`.

A partir da versão 1.4.0, o Agent instalado como Serviço consulta atualizações,
baixa novas versões com distribuição escalonada, valida o hash SHA-256 e utiliza
um script separado para substituir o executável com possibilidade de rollback.
Por padrão, os computadores distribuem o início dos downloads ao longo de uma
hora, evitando que centenas de máquinas sobrecarreguem a rede ao mesmo tempo.
O servidor também possui a chave operacional
`SENTINELA_AGENT_UPDATES_ENABLED=false` para suspender imediatamente a oferta de
atualizações sem interromper o painel ou o recebimento de heartbeats.

O Agent coleta nome da máquina, Windows, usuário atual, IPv4, memória e discos. No estágio atual, o heartbeat envia nome da máquina, horário da coleta, IPv4, disponibilidade da rede e versão do Agent.

## Requisitos

- Windows
- .NET SDK 10

## Compilação

```powershell
dotnet restore Sentinela.Agent.slnx
dotnet build Sentinela.Agent.slnx --no-restore
```

## Execução local

Servidor:

```powershell
dotnet run --project Sentinela.Server
```

Agent:

```powershell
$env:SENTINELA_SERVER_URL = "http://localhost:5080"
dotnet run --project Sentinela.Agent.csproj
```

## Server como Serviço do Windows

O pacote publicado do Server inclui `Install-SentinelaServer.ps1` e
`Uninstall-SentinelaServer.ps1`. O instalador deve ser executado no PowerShell
como Administrador e recebe o endereço fixo que os Agents utilizarão:

```powershell
powershell.exe -ExecutionPolicy Bypass -File .\Install-SentinelaServer.ps1 `
  -PublicUrl "http://192.168.0.10:5080"
```

Em um teste doméstico cuja rede Wi-Fi esteja classificada como Pública, use
também `-AllowPublicNetwork`. Na empresa, prefira manter a liberação padrão
somente para redes de Domínio e Privadas.

A configuração persistente fica em
`C:\Program Files\Sentinela Master Health\Server\sentinela-server-settings.json`.
Variáveis de ambiente com os mesmos nomes continuam tendo prioridade.

O cadastro administrativo dos dispositivos armazena Patrimônio, Nome, Setor e
Andar em `C:\ProgramData\Sentinela Master Health\Server\device-metadata.json`.
O Patrimônio é tratado como texto, preserva zeros à esquerda e deve ser único.
O painel permite editar esses campos e combinar busca com filtros de estado,
setor e andar sem reinstalar o Agent.

O histórico de descoberta, perda de conexão, retorno e alteração cadastral
é armazenado em SQLite no arquivo
`C:\ProgramData\Sentinela Master Health\Server\sentinela-history.db`. Heartbeats
normais não geram eventos, evitando crescimento desnecessário do banco.

Quando um computador deixa de enviar heartbeats, o servidor abre um incidente
persistente e o painel mantém um alerta vermelho visível. O incidente não possui
fechamento manual: ele é resolvido automaticamente quando o Agent volta a se
comunicar. Isso evita esconder uma falha que ainda não foi realmente corrigida.

O `Sentinela.Technician` consulta esses incidentes sem abrir o navegador. Ele roda
sem terminal, inicia junto com a sessão do Windows e mostra uma janela pequena no
canto inferior direito. A janela não rouba o foco e desaparece somente quando os
incidentes são resolvidos. Se o próprio servidor ficar indisponível, o aplicativo
também mantém um aviso local para a equipe de TI.

O alerta não possui botão de fechar e o ícone de bandeja não oferece encerramento
manual. Instalação, atualização e remoção são operações administrativas.

## Estado do projeto

Esta versão é um protótipo funcional. O histórico de eventos e os cadastros são
persistidos localmente, mas o estado atual dos computadores é reconstruído em
memória conforme os Agents voltam a enviar heartbeats. A comunicação HTTP ainda
não possui autenticação ou HTTPS e não deve ser exposta diretamente à internet.
