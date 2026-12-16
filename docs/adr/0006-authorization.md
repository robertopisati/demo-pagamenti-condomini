# ADR-0006 — Ruoli e autorizzazione delle fatture

## Contesto

**Il single-tenant è una semplificazione esplicita di questo PoC.** Una sola installazione rappresenta un solo cliente, lo studio di amministrazione. Tutti gli utenti appartengono allo stesso studio. I condomini sono entità gestite dallo studio. L’approvatore può valutare le fatture di tutti i condomini. Il modello non offre isolamento fra clienti né autorizzazioni per singolo condominio.

## Decisione

Estendiamo [ADR-0004](0004-authentication.md) con i ruoli di ASP.NET Core Identity. Resta obbligatorio il [secondo fattore](0005-totp.md). La validazione Bearer controlla soggetto e `amr=mfa`. Le policy verificano il claim firmato `role`. La policy amministrativa richiede `Administrator`, quella di approvazione accetta entrambi i ruoli. Anche le notifiche personali e l’hub richiedono quest’ultima policy. Il server ricava sempre attore e destinatario della consultazione da `sub`.

## Matrice delle autorizzazioni

| Operazione | Administrator | InvoiceApprover |
|---|---|---|
| Configurazione, accesso MFA, recupero e uscita | Sì | Sì |
| Panoramica e anagrafiche autonome | Sì | No |
| Registrazione ed elenco completo delle fatture | Sì | No |
| Elenco, dettaglio e approvazione delle fatture validate in attesa | Sì | Sì |
| Disposizioni, storico ed esiti finanziari | Sì | No |
| Notifiche personali via REST e SignalR, lettura | Sì | Sì |
| Avviso di fattura validata | No | Sì |
| Avviso di autorizzazione ed esiti del Worker | Sì | No |

## Conseguenze

Il minimo privilegio limita l’approvatore alle informazioni necessarie per decidere. Filtrare solo i menu lascerebbe accessibili le API. Riutilizzare la risposta amministrativa esporrebbe la disposizione anche in caso di ripetizione. I contratti dedicati aggiungono tre rotte e condividono il servizio transazionale. L’approvazione registra l’attore effettivo anche quando il destinatario della notifica è diverso.

Non imponiamo la segregazione dei compiti. L’amministratore può registrare e approvare la stessa fattura. I due profili demo hanno destinatari fissi. Non sono previste assegnazioni dinamiche, deleghe o gestione dei ruoli. I privilegi nel JWT valgono fino alla scadenza. Un servizio per più clienti richiederebbe un progetto specifico di isolamento dei dati e dei canali.
