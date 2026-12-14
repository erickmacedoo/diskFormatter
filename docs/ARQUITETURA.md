# Arquitetura do Sistema — DiskFormatter

## 1. Visão Geral e Estilo Arquitetural

O **DiskFormatter** adota **Clean Architecture** combinada com o padrão **MVVM (Model-View-ViewModel)** na camada de apresentação WPF. O objetivo é isolar completamente as regras de segurança, validações e conformidade LGPD dos mecanismos de sistema operacional (WMI, VDS/Win32, UAC) e da interface gráfica.

```text
[ DiskFormatter.UI ] ──▶ [ DiskFormatter.Infrastructure ] ──▶ [ DiskFormatter.Core ]
        │                                                               ▲
        └───────────────────────────────────────────────────────────────┘
[ DiskFormatter.ElevatedHelper ] ───────────────────────────────────────┘
```

### Regra de Dependência

1. **`DiskFormatter.Core`**: não referencia nenhuma outra camada do projeto, nem bibliotecas de UI (`PresentationFramework`) ou `System.Management`. Contém apenas lógica pura de domínio, validações, mascaramento LGPD e interfaces.
2. **`DiskFormatter.Infrastructure`**: implementa os contratos de `Core` usando APIs nativas de Windows (WMI para descoberta, arquivo local para auditoria LGPD e `ProcessStartInfo` com `Verb = "runas"` para acionar o helper).
3. **`DiskFormatter.ElevatedHelper`**: binário CLI independente com manifesto `requireAdministrator`, responsável exclusivamente por validar e executar operações privilegiadas solicitadas pela UI sob demanda.
4. **`DiskFormatter.UI`**: aplicação WPF (`asInvoker`) responsável por apresentar os discos, coletar rótulo/sistema de arquivos/modo e disparar fluxos de confirmação dupla.
5. **`DiskFormatter.Tests`**: testa `Core` e `Infrastructure` usando dublês/mocks em memória, garantindo zero risco a dispositivos físicos durante CI/testes.

---

## 2. Compatibilidade Multi-Versão (Windows 7 SP1 / 10 / 11)

Para atender **Windows 7 SP1, Windows 10 e Windows 11** sem exigir instalação de runtimes adicionais pelo usuário final:

- **Target Framework**: `.NET Framework 4.7.2` (`net472`), suportado em Windows 7 SP1+, Windows 8.1, Windows 10 e Windows 11.
- **API de Descoberta de Discos**: utilização de **WMI (`System.Management`)** com as classes clássicas:
  - `Win32_DiskDrive` (fabricante/modelo, capacidade total, tipo de interface, número de série);
  - `Win32_DiskPartition` e `Win32_DiskDriveToDiskPartition` (partições ocultas/sistema/EFI/MSR/recuperação para cálculo de *Reservado para o sistema*);
  - `Win32_LogicalDisk` e `Win32_LogicalDiskToPartition` (letra de unidade, rótulo atual, sistema de arquivos, espaço livre e detecção de volume de boot/sistema).
  - *Motivo técnico*: o módulo PowerShell `Storage` (`Get-Disk`/`Format-Volume`) existe apenas a partir do Windows 8/10, enquanto WMI `Win32_*` é nativo desde o Windows 7.
- **Manifesto de Compatibilidade**: `app.manifest` declara explicitamente os GUIDs de `supportedOS` para Windows 7, 8, 8.1 e 10/11, além de suporte DPI-aware.

---

## 3. Segurança e Fluxo de Elevação UAC Sob Demanda

Processos no Windows não podem elevar seus próprios privilégios após iniciados. Por isso adotamos a separação de dois executáveis:

1. **Abertura da Aplicação**: `DiskFormatter.UI.exe` inicia com `requestedExecutionLevel level="asInvoker"` (sem prompt UAC). A listagem de discos via WMI funciona em modo somente leitura.
2. **Solicitação de Ação Escrita** (`Aplicar Rótulo` ou `Formatar`):
   - A UI valida localmente com `VolumeLabelValidator` e `DiskSafetyGuard`.
   - Para formatação, exige **confirmação dupla** em modal dedicado.
   - `UacElevatedDiskOperations` inicia `DiskFormatter.ElevatedHelper.exe` com `UseShellExecute = true` e `Verb = "runas"`.
3. **Execução Isolada no Helper**:
   - O Windows exibe o prompt UAC nativo ao usuário.
   - `DiskFormatter.ElevatedHelper.exe` recebe argumentos estritos e tipados (sem concatenação de shell arbitrário), revalida todas as travas de proteção do disco do SO, executa a operação solicitada e retorna código de saída padronizado.
   - A UI atualiza a lista via WMI e grava a entrada anonimizada no log local LGPD.

---

## 4. Fluxo de Dados para Leitura e Rótulo

1. `WmiDiskDiscoveryService` consulta discos físicos e suas partições associadas.
2. Partições marcadas como sistema/EFI/MSR/recuperação (ou diferença entre capacidade bruta do disco e soma das partições de dados) compõem o campo **Reservado para o sistema**.
3. Caso um disco físico contenha partição de boot ou a unidade do sistema operacional (`Environment.SystemDirectory`), `StorageDevice.ContainsOperatingSystem` recebe `true`, bloqueando qualquer escrita na UI e no `DiskSafetyGuard`.
4. Ao submeter um **Rótulo** na UI, a aplicação aciona o fluxo de renomeação imediata no volume selecionado e reflete o novo rótulo na coluna **Rótulo**, mantendo o valor disponível caso o usuário prossiga com uma formatação.
