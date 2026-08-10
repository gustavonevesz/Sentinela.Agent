# Sentinela Master Health

Sistema interno para monitoramento da saúde de computadores Windows.

Este README é a **fonte principal de contexto técnico e de continuidade do
projeto**. Ele deve permitir que uma pessoa, outra instalação do Codex ou outra
inteligência artificial retome o desenvolvimento sem depender do histórico de
conversas de um computador específico.

> O projeto ainda é uma prova de conceito doméstica funcional. Ele não está
> pronto para uma implantação definitiva na empresa. Consulte as seções
> [Limitações e segurança](#limitações-e-segurança) e
> [Roadmap](#roadmap-recomendado).

## Visão do produto

O objetivo do Sentinela Master Health é dar à equipe de TI uma visão central da
disponibilidade e da saúde dos computadores da empresa.

Na visão final, o sistema deverá:

- manter um Agent silencioso em cada computador Windows;
- identificar rapidamente computadores offline e problemas de saúde;
- exibir inventário de hardware e utilização de recursos;
- manter histórico de eventos, incidentes e ações administrativas;
- apresentar um painel Web para consulta e administração;
- mostrar alertas pequenos e sobrepostos nos computadores dos técnicos;
- distribuir atualizações sem visitar centenas de computadores;
- executar rotinas operacionais autorizadas e auditáveis;
- possuir backup, autenticação, comunicação segura e integração futura com o
  sistema de estoque.

O ambiente esperado na empresa tem aproximadamente **300 computadores**, em sua
maioria conectados por Ethernet. O primeiro ambiente de desenvolvimento utiliza
apenas dois computadores Windows em uma rede doméstica.

## Estado atual em 09/08/2026

| Componente | Versão | Situação |
| --- | ---: | --- |
| `Sentinela.Agent` | 1.4.2 | Funcional como console e Serviço do Windows |
| `Sentinela.Server` | 1.3.0 | Funcional como servidor Web e Serviço do Windows |
| `Sentinela.Technician` | 1.0.1 | Funcional como aplicativo de bandeja sem terminal |

Já está implementado:

- coleta local de nome da máquina, Windows, usuário, IPv4 principal, estado da
  rede, RAM total, discos e espaço livre;
- envio de inventário na inicialização do Agent;
- heartbeat HTTP a cada 5 segundos;
- detecção local de perda e retorno da interface de rede principal;
- encerramento correto com `Ctrl+C` quando executado no terminal;
- execução silenciosa do Agent como Serviço do Windows;
- recepção central de Agents e inventários;
- classificação de um computador como offline após 15 segundos sem heartbeat;
- painel Web com computadores online e offline;
- cadastro administrativo por Patrimônio, Nome, Setor e Andar;
- busca e filtros combinados por estado, setor e andar;
- histórico persistente de descoberta, perda de comunicação, retorno e alteração
  cadastral;
- incidentes persistentes, resolvidos automaticamente quando o computador volta;
- download de um pacote de instalação do Agent pela rede local;
- atualização automática e escalonada do Agent, com validação SHA-256 e rollback;
- Server instalado como Serviço do Windows, com recuperação após falhas;
- notificador do técnico no canto inferior direito, sem roubar o foco;
- aviso vermelho de computador sem comunicação;
- aviso local quando o próprio Server fica indisponível;
- desaparecimento automático da notificação quando o problema é resolvido.

Ainda **não** está implementado:

- login, perfis de acesso ou autorização no painel;
- autenticação individual dos Agents;
- HTTPS ou criptografia da comunicação;
- persistência completa do estado atual e das métricas de cada computador;
- monitoramento contínuo de CPU, consumo de RAM, temperatura, SMART ou lentidão;
- detecção confiável de desconexão de monitor, teclado e mouse;
- backup automático;
- atualização automática do Server e do Sentinela Técnico;
- Wake-on-LAN e agendamentos operacionais;
- limpeza programada de Chrome, temporários, `prefetch` ou `recent`;
- integração com estoque;
- preparação e testes de carga para 300 computadores.

## Arquitetura atual

O projeto segue uma arquitetura deliberadamente simples para a prova de
conceito:

```text
Computador monitorado                         Computador da equipe de TI
┌────────────────────┐                       ┌────────────────────────┐
│ Sentinela.Agent    │── heartbeat/inventário ─▶ Sentinela.Server     │
│ Serviço do Windows │                       │ API + painel + dados   │
└────────────────────┘                       └───────────┬────────────┘
                                                       │ incidentes
                                                       ▼
                                            ┌────────────────────────┐
                                            │ Sentinela.Technician   │
                                            │ bandeja + notificação  │
                                            └────────────────────────┘
```

### Decisões arquiteturais

| Decisão | Motivo e vantagem | Limitação atual |
| --- | --- | --- |
| Server como monólito modular | Implantação e diagnóstico simples para uma equipe pequena | Os módulos ainda não possuem fronteiras formais |
| Agent independente | Continua coletando e tentando comunicar mesmo sem painel aberto | Depende do endereço configurado do Server |
| Comunicação HTTP direta | Suficiente para validar o fluxo em dois computadores | Não é segura para produção |
| SQLite e JSON locais | Zero infraestrutura adicional na prova de conceito | Persistência e concorrência devem ser revistas antes de grande escala |
| Serviços do Windows | Inicialização e recuperação automáticas, sem terminal para usuários | Instalação e atualização exigem privilégio administrativo |
| Poucas classes e abstrações | Mantém o incremento compreensível e testável | Clean Architecture completa ainda não é necessária |
| Sem broker de mensagens | Menos componentes e falhas operacionais no início | Pode ser reavaliado apenas se carga e desacoplamento realmente exigirem |

SOLID, separação de responsabilidades e nomes explícitos devem continuar sendo
aplicados. DDD e camadas adicionais devem surgir somente quando regras de negócio
mais complexas justificarem a estrutura, evitando abstrações prematuras.

## Componentes

### Sentinela.Agent

É instalado em cada computador monitorado.

Responsabilidades atuais:

- coletar o inventário básico do Windows;
- escolher somente uma interface IPv4 válida, ativa, com gateway, ignorando
  loopback, túneis, WSL e adaptadores virtuais sem rota principal;
- enviar inventário ao iniciar;
- enviar heartbeat a cada 5 segundos;
- registrar mudanças locais de rede;
- tentar novamente quando Server ou rede estão indisponíveis;
- consultar atualizações a cada minuto quando executado como Serviço;
- baixar o novo `.exe`, conferir tamanho e SHA-256, atualizar e realizar rollback
  se a nova versão não permanecer em execução.

A atualização automática fica desativada propositalmente quando o Agent é
executado no terminal. Isso evita que uma execução de desenvolvimento substitua
o próprio binário.

### Sentinela.Server

É o centro do sistema e deve ficar em um computador conhecido da rede local.

Responsabilidades atuais:

- receber heartbeats e inventários;
- manter o estado atual dos computadores em memória;
- marcar offline após 15 segundos sem heartbeat;
- persistir eventos, incidentes e cadastros administrativos;
- servir a API e o painel Web na porta 5080 por padrão;
- gerar o pacote de instalação do Agent já configurado para o endereço público;
- oferecer e escalonar atualizações do Agent;
- aplicar limites simples aos downloads;
- resolver incidentes automaticamente no retorno do Agent.

O painel Web faz parte do Server. Não existe um projeto separado para o
Dashboard neste estágio.

### Sentinela.Technician

É instalado somente nos computadores da equipe de TI.

Responsabilidades atuais:

- iniciar automaticamente quando o técnico entra no Windows;
- consultar incidentes ativos a cada 2 segundos;
- permanecer na bandeja do Windows, sem terminal;
- exibir uma notificação pequena, no canto inferior direito e sobre outras
  janelas, sem roubar o foco;
- mostrar Patrimônio, Nome, Setor, Andar, estado e horário;
- omitir nomes técnicos como `DESKTOP-...` da notificação;
- impedir fechamento manual do alerta;
- ocultar o alerta somente após a resolução real;
- avisar quando o Server não pode ser consultado.

O nome técnico da máquina continua armazenado internamente porque identifica o
Agent, mas não precisa ser apresentado no alerta ao técnico.

## Fluxos principais

### Heartbeat e incidente offline

1. O Agent envia heartbeat a cada 5 segundos.
2. O Server registra o horário real em que recebeu a mensagem.
3. Após 15 segundos sem mensagem, o Server marca o dispositivo como offline.
4. Um evento e um incidente persistente são criados.
5. O Sentinela Técnico consulta o incidente e mostra o alerta.
6. Quando um novo heartbeat chega, o Server marca o computador online.
7. O incidente é resolvido automaticamente e o alerta desaparece.

O heartbeat local continua sendo executado mesmo sem internet. Ele representa a
tentativa periódica do Agent, não a confirmação de entrega. O estado realmente
usado pelo painel depende do recebimento no Server.

### Atualização automática do Agent

1. Uma nova versão do Agent é publicada dentro do pacote do Server.
2. O Server divulga versão, tamanho, hash SHA-256 e atraso máximo.
3. Cada computador calcula um atraso determinístico diferente.
4. O Agent confere novamente se a versão ainda está disponível.
5. O download é validado antes da instalação.
6. Um processo separado substitui o `.exe` e reinicia o Serviço.
7. Se a nova versão falhar, o atualizador tenta restaurar a anterior.

O atraso padrão máximo é de uma hora. Isso evita que aproximadamente 300
computadores iniciem o download ao mesmo tempo.

### Identificação administrativa

- `MachineName`: identificação técnica enviada automaticamente pelo Windows;
- `AssetTag`: patrimônio, tratado como texto, único e preservando zeros à esquerda;
- `DisplayName`: nome amigável do posto ou computador;
- `Department`: setor;
- `Floor`: andar.

Não use o nome da atendente como identidade permanente. Pessoas e posições podem
mudar; patrimônio e localização operacional são referências mais estáveis.

## Dados e arquivos importantes

| Item | Caminho padrão |
| --- | --- |
| Projeto local | `C:\Projects\Sentinela.Agent` |
| Agent instalado | `C:\Program Files\Sentinela Master Health\Agent` |
| Logs do Agent | `C:\ProgramData\Sentinela Master Health\Logs` |
| Atualizações baixadas | `C:\ProgramData\Sentinela Master Health\Updates` |
| Server instalado | `C:\Program Files\Sentinela Master Health\Server` |
| Dados do Server | `C:\ProgramData\Sentinela Master Health\Server` |
| Sentinela Técnico | `C:\Program Files\Sentinela Master Health\Technician` |

Arquivos persistentes atuais do Server:

- `device-metadata.json`: Patrimônio, Nome, Setor e Andar;
- `sentinela-history.db`: eventos e incidentes em SQLite.

O estado atual dos dispositivos e o inventário recebido ainda ficam em memória.
Após reiniciar o Server, os Agents reaparecem conforme enviam novos heartbeats e
inventários. Essa é uma limitação conhecida, não perda do histórico persistente.

Os logs diários do Agent são mantidos por 30 dias. Quando não há permissão para
gravar em `ProgramData`, a execução em terminal tenta usar a pasta `logs` ao lado
do executável.

## API atual

| Método e rota | Uso |
| --- | --- |
| `POST /api/heartbeats` | Recebe heartbeat do Agent |
| `POST /api/inventory` | Recebe inventário inicial |
| `GET /api/devices` | Lista o estado atual conhecido |
| `GET /api/events` | Consulta eventos recentes |
| `GET /api/incidents` | Consulta incidentes ativos ou históricos |
| `PUT /api/devices/{machineName}/metadata` | Atualiza Patrimônio, Nome, Setor e Andar |
| `GET /api/agent-release` | Informa a versão disponível do Agent |
| `GET /downloads/agent-update` | Entrega o executável para atualização automática |
| `POST /downloads/agent` | Entrega o pacote inicial mediante código temporário |

Essas rotas ainda não possuem autenticação. Elas não formam um contrato de API
estável e poderão mudar durante os próximos incrementos.

## Requisitos de desenvolvimento

- Windows 10 ou Windows 11;
- .NET SDK 10;
- PowerShell 5.1 ou superior;
- Git;
- GitHub CLI (`gh`) autenticado para o fluxo atual de publicação.

Os `.exe` publicados são autossuficientes. Portanto, os computadores que apenas
executam o Agent, Server ou Sentinela Técnico não precisam ter o .NET SDK 10
instalado.

## Preparação em outro computador de desenvolvimento

O histórico de uma conversa com IA pode não acompanhar automaticamente outro
computador. O código, os commits e este README devem ser tratados como a fonte de
verdade.

1. Instale Git, .NET SDK 10, VS Code e GitHub CLI.
2. Crie uma nova chave SSH para aquele computador. Nunca copie a chave privada
   para o repositório.
3. Adicione somente a chave pública à conta do GitHub.
4. Clone o repositório privado:

```powershell
cd C:\Projects
git clone git@github.com:gustavonevesz/Sentinela.Agent.git
cd C:\Projects\Sentinela.Agent
```

5. Confira o contexto antes de alterar código:

```powershell
git status -sb
git log --oneline -10
dotnet --version
dotnet restore Sentinela.Agent.slnx
dotnet build Sentinela.Agent.slnx --no-restore
```

6. Entregue à nova IA este README e peça que confira o código antes de propor o
   próximo incremento.

Texto curto sugerido para iniciar uma nova conversa:

> Estamos continuando o projeto Sentinela Master Health do repositório atual.
> Leia o README inteiro e confira o código antes de alterar arquivos. Preserve a
> arquitetura incremental, apresente um plano curto antes das mudanças, não
> instale pacotes sem justificar, compile e teste, faça commits pequenos e envie
> ao GitHub. Comece informando o estado atual, as limitações e o próximo incremento
> recomendado. Não implemente itens futuros como se já estivessem aprovados.

## Compilação e execução local

Restaurar e compilar toda a solução:

```powershell
dotnet restore Sentinela.Agent.slnx
dotnet build Sentinela.Agent.slnx --no-restore
```

Executar o Server no terminal:

```powershell
dotnet run --project Sentinela.Server
```

Executar o Agent apontando para o Server local:

```powershell
$env:SENTINELA_SERVER_URL = "http://127.0.0.1:5080"
dotnet run --project Sentinela.Agent.csproj
```

Executar o Sentinela Técnico:

```powershell
$env:SENTINELA_SERVER_URL = "http://127.0.0.1:5080"
dotnet run --project Sentinela.Technician
```

Não execute simultaneamente no terminal e como Serviço o mesmo componente durante
um teste. Isso pode causar porta ocupada, instância duplicada ou diagnóstico
incorreto.

## Instalação no Windows

Os instaladores PowerShell devem ser executados como Administrador. Os pacotes
publicados contêm os scripts necessários ao lado dos executáveis.

### Server

Exemplo:

```powershell
powershell.exe -ExecutionPolicy Bypass -File .\Install-SentinelaServer.ps1 `
  -PublicUrl "http://192.168.0.10:5080"
```

Em uma rede doméstica classificada como Pública, use `-AllowPublicNetwork` apenas
durante o teste autorizado. Na empresa, prefira os perfis de firewall `Domain` e
`Private`.

O endereço passado em `PublicUrl` é gravado no pacote do Agent. Se o IP do Server
mudar, Agents já instalados continuarão tentando o endereço antigo. Para o
ambiente empresarial, configure IP reservado ou estático e, preferencialmente,
um nome DNS interno antes da implantação.

### Agent

No computador monitorado, extraia o pacote baixado pelo Server e execute:

```powershell
powershell.exe -ExecutionPolicy Bypass -File .\Install-SentinelaAgent.ps1
```

### Sentinela Técnico

Somente nos computadores da equipe de TI:

```powershell
powershell.exe -ExecutionPolicy Bypass -File .\Install-SentinelaTechnician.ps1 `
  -ServerUrl "http://192.168.0.10:5080" `
  -PollIntervalSeconds 2
```

O Sentinela Técnico cria atalhos na inicialização comum do Windows e no menu
Iniciar. Sua instalação, atualização e remoção são operações administrativas.

## Configurações

### Agent

Prioridade do endereço do Server:

1. argumento `--server-url`;
2. variável `SENTINELA_SERVER_URL`;
3. arquivo `sentinela-server.txt` ao lado do executável;
4. padrão `http://127.0.0.1:5080`.

### Server

| Chave | Finalidade | Padrão |
| --- | --- | --- |
| `SENTINELA_LISTEN_URL` | Endereço em que o Server escuta | `http://0.0.0.0:5080` |
| `SENTINELA_PUBLIC_URL` | Endereço usado pelos Agents | IPv4 principal detectado |
| `SENTINELA_DATA_DIRECTORY` | Diretório persistente | pasta do Server em `ProgramData` |
| `SENTINELA_DOWNLOAD_CODE` | Código do pacote inicial | 8 caracteres aleatórios por execução |
| `SENTINELA_UPDATE_ROLLOUT_SECONDS` | Distribuição dos downloads | 3600 segundos |
| `SENTINELA_AGENT_UPDATES_ENABLED` | Pausa ou libera atualizações | `true` |

Quando instalado, o Server mantém essas chaves em
`sentinela-server-settings.json` dentro de sua pasta em `Program Files`.

### Sentinela Técnico

O arquivo `sentinela-technician-settings.json` armazena `ServerUrl` e
`PollIntervalSeconds`. A variável `SENTINELA_SERVER_URL` tem prioridade sobre o
arquivo.

## Diagnóstico rápido

Verificar os Serviços:

```powershell
Get-Service SentinelaMasterHealthServer,SentinelaMasterHealthAgent
```

Testar a porta a partir de outro computador:

```powershell
Test-NetConnection 192.168.0.10 -Port 5080
```

Consultar o painel local:

```text
http://127.0.0.1:5080/
```

Consultar dispositivos pela API:

```powershell
Invoke-RestMethod http://127.0.0.1:5080/api/devices
```

Se dois computadores conectados ao mesmo hotspot de celular não se alcançarem,
confira os IPv4 atuais com `ipconfig`. Hotspots podem trocar endereços quando a
conexão é refeita e alguns modelos isolam clientes Wi-Fi. O fato de ambos terem
internet não garante que estejam na mesma rede local alcançável.

## Ambiente doméstico atual

O notebook de desenvolvimento também hospeda temporariamente:

- o Serviço `SentinelaMasterHealthServer`;
- o painel na porta 5080;
- o `Sentinela.Technician` 1.0.1.

Um segundo computador é usado como piloto do Agent. O endereço observado do
notebook durante os testes foi `172.20.10.4`, fornecido por hotspot de celular.
Esse endereço é **temporário** e deve ser conferido novamente com `ipconfig` após
desligar, reconectar ou trocar a rede.

Na empresa haverá outro computador Server e outro endereço. Não codifique o IP
doméstico no código-fonte. Use o instalador e as configurações próprias do
ambiente.

## Limitações e segurança

O protótipo atual deve permanecer em uma rede local controlada.

- painel e API não exigem login;
- Agent e Server não se autenticam mutuamente;
- HTTP permite leitura e alteração do tráfego por alguém com acesso à rede;
- o código temporário protege apenas o download inicial do pacote;
- o endpoint de atualização ainda não autentica individualmente cada Agent;
- não existe autorização por função, auditoria administrativa completa ou gestão
  de sessão;
- os cadastros e o SQLite não possuem backup automático;
- não existe assinatura digital do executável; o hash atual protege a integridade
  durante a atualização, mas é fornecido pelo mesmo Server;
- o projeto não deve ser exposto diretamente à internet;
- senhas administrativas, chaves SSH, tokens e segredos nunca devem ser gravados
  no código, README, `.env` versionado ou commits.

Um arquivo `.env` ignorado pelo Git pode ajudar em desenvolvimento local, mas não
é um cofre e não deve armazenar credenciais administrativas usadas para controlar
300 computadores. Na versão empresarial, prefira contas de serviço com privilégio
mínimo e um mecanismo apropriado de segredos.

## Roadmap recomendado

O roadmap é uma direção técnica, não autorização para implementar tudo de uma
vez. Cada item deve virar um incremento vertical pequeno, testável e revisado.

### Etapa 1 — Base segura para piloto empresarial

Prioridade mais alta antes de instalar amplamente:

1. definir endereço estável do Server por reserva DHCP/IP e DNS interno;
2. implementar login local do painel com senha armazenada por hash forte;
3. separar autenticação de técnicos e autenticação de Agents;
4. criar processo de cadastro ou emissão de credenciais por Agent;
5. proteger comunicação com HTTPS na rede interna;
6. persistir estado atual e inventário dos dispositivos;
7. criar backup e restauração testados dos dados do Server;
8. registrar auditoria das alterações administrativas;
9. automatizar atualização do Server e do Sentinela Técnico com rollback;
10. realizar piloto controlado com poucos computadores da empresa.

### Etapa 2 — Saúde e inventário

- amostrar uso de CPU, RAM, disco e tempo de atividade;
- definir agregação para não gravar uma linha a cada poucos segundos por máquina;
- criar limites configuráveis e níveis de severidade;
- identificar processos que mais consomem recursos quando houver lentidão;
- ampliar inventário de processador, fabricante, modelo, número de série, rede e
  armazenamento;
- investigar temperatura e SMART considerando suporte diferente entre hardwares;
- criar gráficos e histórico de saúde no painel.

Antes de coletar processos, usuários ou atividade, definir formalmente necessidade,
retenção, acesso e política de privacidade da empresa.

### Etapa 3 — Periféricos e alertas

- detectar mudanças de monitor pelas APIs do Windows;
- estudar presença de teclado e mouse por dispositivos HID;
- diferenciar desconexão física, suspensão, troca de porta e driver;
- evitar alertas falsos em máquinas com mais de um dispositivo;
- adicionar agrupamento, agravamento e priorização dos incidentes;
- permitir filtros e silenciamento administrativo auditado, sem simplesmente
  esconder uma falha ainda ativa.

### Etapa 4 — Automação operacional

- Wake-on-LAN antes do expediente, condicionado a suporte de BIOS, placa de rede,
  energia e configuração do Windows;
- agendamentos centralizados com confirmação de execução;
- rotinas de manutenção versionadas, auditadas e com rollback quando aplicável;
- limpeza semanal controlada dos dados realmente necessários do Chrome para o
  fluxo do WeTalkie;
- tratamento separado de `temp`, `%temp%`, `prefetch` e `recent`.

Essas limpezas **não estão implementadas**. Apagar histórico ou pastas de perfis
de usuários pode causar perda de sessões, preferências e evidências de diagnóstico.
O Serviço do Windows também não representa automaticamente o perfil da atendente
conectada. A rotina deverá ser validada em máquinas piloto, limitar o que remove e
registrar resultado, horário e versão da política.

### Etapa 5 — Escala corporativa e integrações

- teste de carga representando 300 ou mais Agents;
- política de retenção, compactação e capacidade do banco;
- avaliar PostgreSQL ou SQL Server quando medições provarem a necessidade;
- filas ou broker somente se a comunicação direta se tornar um gargalo real;
- alta disponibilidade e recuperação do Server;
- integração com estoque pelo patrimônio;
- múltiplas unidades, setores e permissões por escopo;
- relatórios, indicadores e exportações;
- assinatura de código e cadeia profissional de releases.

## Próximo incremento recomendado

Não começar por métricas, Wake-on-LAN ou limpeza automática.

O próximo incremento recomendado é a **base de acesso seguro para o piloto**:

1. documentar como o Server terá endereço fixo ou DNS interno;
2. criar um login local simples para o painel;
3. proteger inicialmente as páginas e operações administrativas;
4. manter heartbeats funcionando durante a mudança;
5. testar acesso autorizado e bloqueio de acesso anônimo em dois computadores.

Depois disso, a autenticação própria dos Agents pode ser adicionada como um
incremento separado. Essa sequência reduz risco sem tentar criar um sistema de
identidade corporativo completo de uma vez.

## Regras de evolução do projeto

- apresentar um plano curto antes de alterar arquivos;
- trabalhar em incrementos verticais pequenos e testáveis;
- não criar todos os módulos futuros antecipadamente;
- não instalar pacotes externos sem justificar necessidade e impacto;
- preservar compatibilidade com Windows e .NET 10;
- compilar toda a solução após alterações relevantes;
- testar o fluxo real em dois computadores quando envolver rede ou instalação;
- usar versões explícitas para Agent, Server e Sentinela Técnico;
- criar commits pequenos, descritivos e enviar ao GitHub;
- não misturar segredos, executáveis publicados ou arquivos locais ao commit;
- atualizar este README quando arquitetura, versões, operação ou roadmap mudarem.

## Critério para considerar um incremento concluído

Um incremento só está concluído quando:

- comportamento e limite foram definidos;
- código foi compilado sem erros;
- teste proporcional ao risco foi executado;
- instalação ou atualização real foi validada quando aplicável;
- falhas conhecidas foram registradas;
- README foi atualizado quando necessário;
- commit e pull request foram criados;
- o sistema anterior continuou funcionando.

## Repositório

Repositório privado:

```text
git@github.com:gustavonevesz/Sentinela.Agent.git
```

Nunca coloque uma chave SSH privada dentro do projeto. Cada computador de
desenvolvimento deve ter sua própria chave em `%USERPROFILE%\.ssh`, e somente a
chave pública deve ser cadastrada no GitHub.
