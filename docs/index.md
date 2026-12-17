---
hide:
  - toc
---
# Gestione dei pagamenti condominiali

Il progetto parte da uno scenario di gestione dei pagamenti condominiali e ne sviluppa l’analisi funzionale, l’architettura e un’implementazione dimostrativa.

L'iniziativa non ha la pretesa di costituire una proposta di implementazione per un prodotto reale, né di rappresentare una soluzione migliore o peggiore rispetto a piattaforme già esistenti, delle quali non conosco l'architettura, i vincoli o lo stato di sviluppo. È un *conversation starter* dove le ipotesi sono formulate esclusivamente per delimitare un esercizio indipendente.

Il mio obiettivo è dimostrare interesse per il dominio applicativo, voglia di fare e capacità di tradurre un problema di business in scelte tecniche motivate, verificabili e proporzionate al contesto. Il valore della dimostrazione non sta nella completezza del prodotto, ma nella coerenza tra analisi, architettura e implementazione, nella cura dei processi finanziari e nella consapevolezza dei compromessi adottati.

## Risultati e qualità ingegneristica

- **Flusso dimostrabile.** Il portale responsive e l’API REST consentono di registrare e approvare fatture e consultare le disposizioni. Il Worker CLI esegue i pagamenti simulati. Il portale mostra gli aggiornamenti in tempo reale e consente di consultare lo storico delle notifiche.
- **Documenti e approvazione.** La [verifica PAdES](adr/0007-document-validation.md) usa una PKI dimostrativa. Solo un esito positivo rende la fattura approvabile e genera l’avviso personale per l’approvatore.
- **Accesso a due fattori.** Ogni sessione richiede password e codice Authenticator o un codice di recupero monouso. Le API e SignalR verificano che il JWT attesti entrambi i fattori. [Configurazione e protezione dal replay](adr/0005-totp.md).
- **Controlli sui pagamenti.** L’idempotenza e i controlli di concorrenza prevengono disposizioni e movimenti simulati duplicati. In caso di esito incerto, la riconciliazione verifica lo stato presso il provider simulato prima di un eventuale reinvio. Lo storico persistente consente di ricostruire le transizioni.
- **Verifiche e riproducibilità.** La suite xUnit comprende 78 test. La prova locale con Postman ha riportato 70 richieste e 109 asserzioni senza errori. GitHub Actions esegue build, test d’integrazione su SQL Server e un collaudo di avvio dello stack dimostrativo. Compose ricrea l’ambiente a partire da sorgenti, migrazioni e dati sintetici.

## Perimetro e approfondimenti

Il PoC usa due account con [ruoli distinti](adr/0006-authorization.md), un simulatore documentale HTTPS e un provider bancario simulato in-process. Il perimetro si ferma al pagamento integrale in euro di una fattura. Contabilità completa, pagamenti parziali, credito, carte, F24 e fatturazione elettronica restano fuori dall’esercizio.

- [Analisi funzionale ed esempio end-to-end](business-analysis.md#esempio-end-to-end) · [Workflow del pagamento](payment-workflow.md) · [Requisiti](requirements.md)
- [Architettura e compromessi](architecture.md) · [Sicurezza e affidabilità](security-and-reliability.md) · [Modello dati](data-model.md)
- [Metodologia di sviluppo e governance dell’AI](development-methodology.md)
