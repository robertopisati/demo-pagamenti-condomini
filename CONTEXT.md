# Contesto del progetto

Repository: `demo-pagamenti-condomini`. Descrizione: PoC di architettura, documentazione e codice per una piattaforma di gestione pagamenti e notifiche.

Obiettivo: mostrare una singola vertical slice end-to-end con due finestre browser (portale desktop e vista mobile responsive), dati condivisi, approvazione di una fattura, esecuzione di un pagamento simulato da terminale e notifica su entrambe le finestre. Dimostrare anche la mancata duplicazione e la gestione dell'esito incerto.

Il progetto privilegia una demo piccola ma verificabile rispetto a una piattaforma completa. Nessun sistema esistente viene riprodotto o sostituito. Le ipotesi sono generiche e non descrivono processi di aziende reali.

La demo usa due account indipendenti, Administrator sul desktop e InvoiceApprover nella seconda sessione. Solo la validazione positiva del PDF firmato abilita l’approvazione e genera l’avviso personale. Dopo la prima configurazione di Authenticator, ogni login richiede password e un TOTP distinto oppure un codice di recupero monouso. Le API e SignalR verificano il JWT con attestazione MFA.

Ambiente confermato: Windows, VS Code con estensioni C# e Codex, SDK .NET 10.0.405 per le verifiche di M8.1, Python 3.14.5, Git e Docker Desktop con WSL 2. Docker Compose avvia SQL Server 2025 Standard Developer in locale. Python è utilizzato esclusivamente per la generazione della documentazione tramite Zensical.

GitHub Pages è attivo per il sito documentale. Il workflow pubblica dopo una build riuscita a ogni push su `main` e può essere avviato manualmente. Le pull request e gli avvii manuali da altri branch eseguono solo la build. Le istruzioni sono nelle [note di pubblicazione](notes/publishing.md).

Documentazione in italiano e codice in inglese. La fonte di verità è il repository; non è necessario trasferire conversazioni private agli agenti.
