# Política de Segurança e Conformidade LGPD — DiskFormatter

Este documento define os controles técnicos e organizacionais adotados pelo **DiskFormatter** em conformidade com a **Lei Geral de Proteção de Dados Pessoais (Lei nº 13.709/2018 — LGPD)** sob abordagem **Privacy by Design** e **Privacy by Default**.

---

## 1. Princípios LGPD Aplicados ao Projeto

| Princípio (Art. 6º LGPD) | Implementação no DiskFormatter |
| --- | --- |
| **Finalidade e Adequação** | O software acessa exclusivamente metadados técnicos de hardware e volumes (modelo, capacidade, sistema de arquivos e rótulo) estritamente necessários para identificar e formatar dispositivos. |
| **Necessidade (Minimização)** | **Proibição absoluta** de enumerar diretórios, abrir arquivos, indexar metadados de arquivos pessoais ou ler setores de dados do usuário. |
| **Transparência** | Avisos claros antes da formatação explicando a diferença técnica entre **Formatação Rápida** e **Formatação Total** quanto à recuperabilidade de dados pessoais. |
| **Segurança e Prevenção** | Execução 100% offline, bloqueio rígido contra formatação acidental do disco do Sistema Operacional, confirmação dupla e elevação UAC apenas sob demanda. |
| **Não-Retenção / Controle do Titular** | Logs operacionais estritamente locais e anonimizados, com botão explícito para exclusão integral do histórico pelo usuário a qualquer momento. |

---

## 2. Política de Zero Telemetria e Operação Offline

1. O aplicativo **não realiza conexões de rede** (sem HTTP clients, sem analytics, sem envio de crash dumps automáticos para servidores externos).
2. Nenhum dado de hardware, rótulo ou histórico operacional sai da máquina do usuário.

---

## 3. Sanitização de Mídias (Art. 16 e Art. 46): Formatação Rápida vs. Total

A escolha do método de formatação impacta diretamente a eliminação segura de dados pessoais:

- **Formatação Rápida (padrão de conveniência na caixa de seleção)**:
  - Recria apenas as estruturas do sistema de arquivos (MFT/FAT), **não sobrescrevendo os setores físicos** onde residem documentos, fotos e dados pessoais anteriores.
  - Dados continuam recuperáveis por ferramentas forenses ou de recuperação.
  - **Regra obrigatória de UI**: enquanto *Formatação Rápida* estiver marcada, a interface exibirá um aviso informativo LGPD orientando que, para descarte, doação, venda ou devolução do dispositivo contendo dados pessoais/sensíveis, recomenda-se **desmarcar** a opção para executar a **Formatação Total**.
- **Formatação Total (caixa de seleção desmarcada)**:
  - Executa sobrescrita completa dos setores do volume (zero-fill / formatação completa do Windows), impedindo recuperação trivial de dados pessoais anteriores e atendendo boas práticas de descarte seguro (Art. 16).

---

## 4. Auditoria Local Anonimizada e Direitos do Titular

Quando operações de renomeação de rótulo ou formatação são concluídas, o `LocalLgpdAuditLogger` registra apenas metadados técnicos mínimos em:
`%LocalAppData%\DiskFormatter\logs\audit.jsonl`

### Regras Obrigatórias de Anonimização

1. **Proibido armazenar**:
   - Nome de usuário do Windows (`Environment.UserName`);
   - Caminho de diretórios pessoais (`C:\Users\...`);
   - Número de série físico em texto claro (`SerialNumber`).
2. **Mascaramento de Identificadores**:
   - `DataMaskingHelper` aplica hash SHA-256 truncado + sufixo mascarado (ex.: `ID-8F3A9C12` ou `****4A2B`), permitindo rastreabilidade técnica local da operação sem expor o serial real do hardware em caso de compartilhamento de log de suporte.
3. **Campos Permitidos no Log**:
   - `TimestampUtc` (ISO-8601 UTC)
   - `Action` (`RenameLabel`, `QuickFormat`, `FullFormat`, `LogsCleared`)
   - `MaskedDeviceId` (identificador mascarado)
   - `TargetFileSystem` (`NTFS`, `ExFat`, `Fat32`)
   - `Success` (`true`/`false`)
   - `SanitizedErrorCode` (código técnico padronizado, sem caminhos pessoais)
4. **Direito de Eliminação (Art. 18, VI)**:
   - A interface fornecerá acesso direto para visualizar os logs locais e um botão **"Limpar Histórico Local (LGPD)"** que remove permanentemente o arquivo de auditoria local.

---

## 5. Checklist de Revisão LGPD para Novos Commits

- [ ] Nenhuma chamada de rede ou telemetria foi introduzida.
- [ ] Nenhum código lê conteúdo de arquivos ou diretórios dentro dos discos listados.
- [ ] Todo log novo utiliza `DataMaskingHelper` e não grava `UserName` nem `SerialNumber` bruto.
- [ ] Mensagens de erro exibidas ou logadas não vazam caminhos pessoais do usuário.
- [ ] O disco/partição do Sistema Operacional permanece bloqueado contra escrita no domínio (`DiskSafetyGuard`) e na UI.
