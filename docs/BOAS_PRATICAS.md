# Boas Práticas de Código, Segurança e Organização — DiskFormatter

## 1. Padrões de Engenharia e Arquitetura

- **Princípios SOLID e Separação de Camadas**:
  - `DiskFormatter.Core` concentra entidades, contratos e regras puras de negócio sem dependências externas.
  - Serviços de infraestrutura são sempre consumidos via interfaces (`IDiskDiscoveryService`, `IElevatedDiskOperations`, `ILgpdAuditLogger`) para permitir testes unitários isolados.
- **Imutabilidade e Fail-Fast**:
  - Modelos de domínio e requisições (`StorageDevice`, `PartitionInfo`, `FormatRequest`, `RenameLabelRequest`) devem ser imutáveis após construção e validados antes de qualquer chamada privilegiada.
- **Funções pequenas e retornos antecipados**:
  - Evitar aninhamento profundo; validar pré-condições com *guard clauses* no início dos métodos.

---

## 2. Segurança Defensiva em Operações de Disco

1. **Bloqueio em Profundidade (Defense in Depth)**:
   - O bloqueio do disco do Sistema Operacional nunca pode depender apenas da interface (`IsEnabled = false`).
   - A regra deve ser validada na UI (`MainViewModel`), na camada de disparo (`UacElevatedDiskOperations`) e novamente dentro do processo elevado (`DiskFormatter.ElevatedHelper`) via `DiskSafetyGuard`.
2. **Prevenção de Injeção de Comandos**:
   - **Nunca** concatenar entrada do usuário (especialmente o campo **Rótulo**) em scripts ou linhas de comando de shell sem sanitização estrita.
   - `VolumeLabelValidator` deve rejeitar caracteres de controle, aspas, redirecionadores e caracteres proibidos pelo sistema de arquivos antes de repassar argumentos ao `ElevatedHelper`.
   - Argumentos entre `UI` e `ElevatedHelper` devem ser passados de forma isolada e tipada (sem interpretar strings arbitrárias via `cmd.exe /c`).
3. **Privilégio Mínimo (UAC Sob Demanda)**:
   - A UI permanece como `asInvoker`.
   - O `ElevatedHelper` executa apenas uma operação específica por invocação e encerra imediatamente após concluir.

---

## 3. Convenções de Código C# / XAML

- **Indentação e Encoding**: definidos em `.editorconfig` (UTF-8, 4 espaços para `.cs` e `.xaml`).
- **Nomenclatura**:
  - Classes, registros, métodos, propriedades e enums em `PascalCase`.
  - Interfaces prefixadas com `I` (`IDiskDiscoveryService`).
  - Campos privados com `_camelCase`.
  - Parâmetros e variáveis locais em `camelCase`.
- **Documentação XML**:
  - Toda interface pública, entidade de domínio, validador e método de segurança deve possuir comentário XML (`/// <summary>`) explicando contrato e motivo das restrições.
- **Tratamento de Exceções**:
  - Nunca engolir exceções silenciosamente (`catch {}`).
  - Converter falhas operacionais em `OperationResult` com mensagens claras ao usuário, sem expor dados sensíveis ou caminhos pessoais em logs.

---

## 4. Estratégia de Testes

- **Regra de Ouro**: testes automatizados **nunca** devem formatar, particionar ou renomear discos reais da máquina de desenvolvimento.
- Toda cobertura automatizada de regras de negócio, validadores, mascaramento LGPD e logger deve rodar sobre mocks ou diretórios temporários isolados (`Path.GetTempPath()`).
- Testes manuais de formatação real (Etapas 3 e 4) devem ser executados exclusivamente contra arquivos **VHD/VHDX virtuais** montados ou dispositivos removíveis dedicados a testes.
