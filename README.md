# DiskFormatter — Formatador de Discos para Windows

Aplicação desktop nativa para Windows (**Windows 7 SP1, Windows 10 e Windows 11**) voltada à inspeção segura de dispositivos de armazenamento conectados, gerenciamento de rótulo e formatação rápida ou total, construída com **Privacy by Design** e conformidade com a **LGPD (Lei nº 13.709/2018)**.

## Principais Requisitos Funcionais

- **Listagem completa de dispositivos conectados**: exibe discos físicos como linhas principais (expansíveis quando houver múltiplas partições de dados), apresentando:
  - Nome disponibilizado pelo fabricante/modelo;
  - Capacidade total de armazenamento;
  - Espaço reservado para o sistema (partições EFI/Reservado pelo Sistema/Recuperação/MSR);
  - Sistema de arquivos (incluindo o armazenamento do Sistema Operacional);
  - Rótulo atual do dispositivo;
  - Ações e status de proteção.
- **Proteção rigorosa do Sistema Operacional**: o disco/partição do sistema operacional é exibido em modo somente leitura com o selo **Sistema / Protegido** e ações de escrita bloqueadas.
- **Rótulo imediato e pré-formatação**: campo **Rótulo** ao lado do botão **Formatar**; ao digitar e submeter um apelido, o rótulo do volume é atualizado no armazenamento (refletindo na coluna Rótulo) e também fica disponível como padrão caso o usuário formate o disco.
- **Formatação Rápida vs. Total**: caixa de seleção **Formatação Rápida** marcada por padrão; ao desmarcá-la, o sistema executa formatação total (sobrescrita completa), exibindo orientação de segurança LGPD sobre recuperação de dados.
- **Zero dependências para o usuário final**: compilado sobre `.NET Framework 4.7.2` (WPF) com empacotamento futuro via instalador `.exe` (Inno Setup).

## Segurança e Conformidade LGPD

- **Execução 100% offline**: sem telemetria, sem requisições de rede e sem acesso ao conteúdo de arquivos dos discos.
- **Privilégio mínimo (UAC sob demanda)**: a interface principal executa como usuário padrão (`asInvoker`) e aciona elevação UAC apenas quando o usuário solicita renomear rótulo ou formatar, via executável auxiliar dedicado (`DiskFormatter.ElevatedHelper.exe`).
- **Auditoria local anonimizada**: registros armazenados apenas localmente em `%LocalAppData%\DiskFormatter\logs\` com números de série mascarados e controle direto do titular para limpar o histórico.

Consulte todos os detalhes em [docs/CONFORMIDADE_LGPD.md](docs/CONFORMIDADE_LGPD.md).

## Estrutura do Projeto

```text
diskFormatter/
├── docs/
│   ├── ARQUITETURA.md
│   ├── BOAS_PRATICAS.md
│   ├── CONFORMIDADE_LGPD.md
│   └── ESPECIFICACAO_UI.md
├── installer/
│   └── README.md
├── src/
│   ├── DiskFormatter.Core/            # Entidades, contratos, validadores e mascaramento LGPD
│   ├── DiskFormatter.Infrastructure/  # Adaptadores WMI, logs locais LGPD e disparador UAC
│   ├── DiskFormatter.ElevatedHelper/  # Executor CLI isolado com requireAdministrator
│   └── DiskFormatter.UI/              # Aplicação WPF (MVVM, asInvoker, tema customizado)
├── tests/
│   └── DiskFormatter.Tests/           # Testes unitários com mocks (sem risco a discos reais)
├── .editorconfig
├── .gitignore
├── Directory.Build.props
└── DiskFormatter.sln
```

## Roadmap por Etapas

- **Etapa 1 (Concluída)**: Documentação completa, regras LGPD, arquitetura limpa, governança de código, esqueletos compiláveis de domínio/infra/UI/helper e testes unitários iniciais.
- **Etapa 2 (Concluída)**: Leitura real WMI (`Win32_DiskDrive`, `Win32_DiskPartition`, `Win32_LogicalDisk`), interface WPF personalizada completa, identificação de posição/baia (`Disco #N`) com SO sempre no topo e atualização automática (*hot-swap*).
- **Etapa 3 (Concluída)**: Execução real sob demanda no `DiskFormatter.ElevatedHelper` (`SetVolumeLabelW`, `Win32_Volume.Format` e fallback `diskpart`) para renomeação de rótulo e formatação rápida/total (`NTFS`, `exFAT`, `FAT32`) com confirmação dupla.
- **Etapa 4 (Atual)**: Empacotamento e geração do instalador Windows `.exe` via Inno Setup (`installer/DiskFormatter.iss` e `installer/build-installer.cmd`).

## Build e Testes (Ambiente de Desenvolvimento)

Requer **.NET SDK 8+** instalado apenas na máquina de desenvolvimento (o binário gerado tem como alvo `net472` para rodar nativamente em Windows 7 SP1, 10 e 11).

```powershell
dotnet restore DiskFormatter.sln
dotnet build DiskFormatter.sln -c Release
dotnet test tests/DiskFormatter.Tests/DiskFormatter.Tests.csproj -c Release
```

## Gerar Instalador `.exe` (Windows 7 SP1 / 10 / 11)

Com o **Inno Setup 6** instalado, execute:

```bat
installer\build-installer.cmd
```

O instalador será gerado em `installer\output\DiskFormatter-Setup-0.1.0.exe`.
