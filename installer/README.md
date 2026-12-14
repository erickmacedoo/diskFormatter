# Empacotamento e Instalador Windows (`.exe`) — DiskFormatter

Esta pasta contém o script oficial do **Inno Setup 6** ([DiskFormatter.iss](DiskFormatter.iss)), o termo informativo LGPD ([PRIVACY_INSTALLER.txt](PRIVACY_INSTALLER.txt)) e o script automatizado ([build-installer.cmd](build-installer.cmd)) para gerar o instalador único `.exe` compatível com **Windows 7 SP1, Windows 10 e Windows 11**.

## Como Gerar o Instalador

1. Certifique-se de ter o **Inno Setup 6** instalado (`ISCC.exe`):
   ```powershell
   winget install --id JRSoftware.InnoSetup --exact
   ```
2. Execute o script na raiz do repositório:
   ```bat
   installer\build-installer.cmd
   ```
3. O instalador será gerado em:
   `installer\output\DiskFormatter-Setup-0.1.0.exe`

## Comportamento do Instalador

- Verifica se o **Microsoft .NET Framework 4.7.2** (ou superior) está instalado antes de prosseguir;
- Instala `DiskFormatter.UI.exe`, `DiskFormatter.ElevatedHelper.exe` e suas bibliotecas;
- Ao concluir a instalação, mantém marcada a opção para abrir o **DiskFormatter** imediatamente sem privilégios elevados permanentes (`runasoriginaluser`);
- Remove logs locais em `%LocalAppData%\DiskFormatter\logs\` ao desinstalar.
