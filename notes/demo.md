# Note operative — scenario dimostrativo

Durata obiettivo 5–7 minuti. Usa un database demo isolato, con i dati sintetici della migrazione iniziale e senza disposizioni autorizzate e dovute prima della prova.

1. Avvia SQL Server, applica le migrazioni e avvia l’applicazione HTTPS seguendo il README. Apri il portale da desktop e da un secondo browser in una finestra stretta. Per un telefono fisico, usa la configurazione HTTPS LAN del README.
2. Accedi con lo stesso account demo nelle due sessioni. Mostra le anagrafiche e registra dal desktop una fattura da 450,00 EUR con scadenza odierna.
3. Apri la fattura dalla sessione mobile, conferma l’approvazione e apri la disposizione. Mostra lo stato **Autorizzato**.
4. Nel terminale configurato per lo stesso database, imposta `$env:PaymentWorker__Simulation = 'Success'` ed esegui `dotnet run --project src/CondoPaymentManager.Worker -- process`.
5. Apri la stessa disposizione anche dal desktop. Usa **Aggiorna** in entrambe le sessioni e mostra **Eseguito**, il riferimento del provider simulato e gli eventi. Ripeti `process` e verifica che riferimento e storico restino invariati.
6. Per mostrare la riconciliazione, registra e approva un’altra fattura già dovuta. Imposta la modalità `TimeoutAfterAcceptance`, esegui `process` e aggiorna per mostrare **Esito incerto**. Imposta la modalità `Success`, esegui `dotnet run --project src/CondoPaymentManager.Worker -- reconcile` e aggiorna per mostrare l’esito recuperato e l’evento di riconciliazione.
