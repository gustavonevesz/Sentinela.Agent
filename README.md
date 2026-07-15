# Sentinela

Protótipo de um sistema interno para monitoramento de computadores Windows.

## Estrutura atual

- `Sentinela.Agent`: coleta informações locais e envia um heartbeat HTTP a cada 10 segundos.
- `Sentinela.Server`: recebe os heartbeats, lista os dispositivos conhecidos e identifica perda de comunicação após 30 segundos.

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

## Estado do projeto

Esta versão é um protótipo funcional. O estado do servidor ainda é mantido somente em memória e a comunicação HTTP ainda não possui autenticação ou HTTPS. Não deve ser exposta diretamente à internet.
