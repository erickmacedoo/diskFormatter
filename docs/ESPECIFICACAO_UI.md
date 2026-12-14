# Especificação Funcional e Visual da Interface (UI/UX) — DiskFormatter

## 1. Diretriz Visual

Interface WPF personalizada (`DiskFormatter.UI`) com tema moderno de alto contraste, cantos arredondados, tipografia legível, ícones claros de status e feedback visual imediato para ações destrutivas e avisos LGPD.

---

## 2. Estrutura da Janela Principal (`MainWindow`)

### Cabeçalho
- Título da aplicação: **DiskFormatter — Gerenciador e Formatador Seguro de Discos**
- Botão **Atualizar Discos** (reconsulta WMI sem elevação UAC)
- Botão **Privacidade e Logs (LGPD)** (abre visualizador de histórico local anonimizado e botão de exclusão de registros pelo titular)

### Área de Listagem de Armazenamento

Cada **Disco Físico** é exibido como linha principal, podendo ser expandido quando houver mais de uma partição/volume de dados:

| Coluna | Descrição | Exemplo |
| --- | --- | --- |
| **Fabricante / Modelo** | Nome fornecido pelo fabricante + interface + selo de proteção se for disco do SO | `Samsung SSD 980 1TB` `[Sistema / Protegido]` |
| **Capacidade Total** | Capacidade bruta formatada (GB/TB) | `931,5 GB` |
| **Reservado p/ Sistema** | Soma do espaço reservado (EFI, MSR, Recuperação, Reservado pelo Sistema) | `616 MB` |
| **Sistema de Arquivos** | Sistema de arquivos atual (ex.: NTFS do armazenamento do SO, exFAT, FAT32) | `NTFS` |
| **Rótulo** | Apelido atual do dispositivo/volume | `DadosBackup` |
| **Ações** | Campo **Rótulo** + botão aplicar rótulo + seletor de Sistema de Arquivos + botão **Formatar** | `[Novo rótulo] [Aplicar] [NTFS v] [Formatar]` |

---

## 3. Regras de Interação dos Controles Obrigatórios

### A. Armazenamento do Sistema Operacional
- Exibido na lista normalmente para transparência (mostrando fabricante, capacidade, espaço reservado e sistema de arquivos do SO).
- Apresenta o selo visual **`Sistema / Protegido`**.
- Campo **Rótulo**, seletor de sistema de arquivos e botão **Formatar** ficam **desabilitados** com tooltip explicativa de segurança.

### B. Campo "Rótulo" ao Lado do Botão "Formatar"
1. Ao lado do botão **Formatar** existe o campo de texto **Rótulo** (com botão de confirmação/submissão ou tecla `Enter`).
2. Quando o usuário digita o apelido e submete:
   - O sistema valida o rótulo conforme as regras do sistema de arquivos atual (`VolumeLabelValidator`).
   - Solicita elevação UAC sob demanda (caso ainda não aplicada naquela ação) para renomear o volume imediatamente no Windows.
   - Em caso de sucesso, atualiza imediatamente a coluna **Rótulo** na tabela sem formatar o disco e mantém esse rótulo pré-preenchido para uma eventual formatação.

### C. Caixa de Seleção "Formatação Rápida"
- Localizada no painel de opções de formatação / barra de ação visível junto ao contexto do disco selecionado (ou no painel superior de parâmetros de formatação).
- **Marcada por padrão** (`IsQuickFormat = true`).
- Caso o usuário deseje realizar a **formatação total**, ele desmarca a caixa.
- **Aviso LGPD Dinâmico**:
  - Quando marcada: exibe alerta discreto em destaque informando que a *Formatação Rápida* mantém dados potencialmente recuperáveis (para descarte ou repasse sob LGPD, desmarque para usar *Formatação Total*).
  - Quando desmarcada: exibe informativo confirmando *Formatação Total (sobrescrita completa)* — operação mais lenta, recomendada para eliminação segura de dados conforme LGPD.

### D. Sistemas de Arquivos Disponíveis na Formatação
- Opções suportadas: **NTFS**, **exFAT**, **FAT32**.
- Para **FAT32**, caso o volume exceda o limite padrão nativo do Windows (> 32 GB), a UI informará a restrição/regra aplicada de forma transparente antes da confirmação.

---

## 4. Fluxo de Confirmação Dupla Antes de Formatar

1. Usuário seleciona disco não-sistema, define opcionalmente o sistema de arquivos e rótulo, e clica em **Formatar**.
2. Abre modal de confirmação dupla exibindo:
   - Modelo do fabricante, capacidade total, sistema de arquivos atual -> novo, rótulo alvo e modo (**Rápida** ou **Total**);
   - Resumo de responsabilidade LGPD e alerta irreversível de perda de dados;
   - Campo de digitação obrigatório solicitando que o usuário digite o **identificador do disco ou rótulo atual** (ex.: `DISCO 1` ou rótulo confirmado) para habilitar o botão **Confirmar Formatação**.
3. Somente após confirmação dupla o Windows solicita elevação UAC sob demanda para `DiskFormatter.ElevatedHelper.exe`.
