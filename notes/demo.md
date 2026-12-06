# Note operative — scenario dimostrativo

Durata obiettivo 5–7 minuti. Usa un database demo isolato, con i dati sintetici della migrazione iniziale e senza disposizioni autorizzate e dovute prima della prova.

1. Avvia SQL Server, applica le migrazioni e avvia l’applicazione HTTPS seguendo il README. Apri il portale da desktop e da un secondo browser in una finestra stretta. Per un telefono fisico, usa la configurazione HTTPS LAN del README.
2. Accedi nelle due sessioni con `demo-admin` e la password dimostrativa `amministratore`. Usa un’istanza isolata con dati sintetici. Mostra le anagrafiche e registra dal desktop una fattura da 450,00 EUR con scadenza odierna.
3. Lascia aperto il dettaglio della fattura su desktop. Apri la fattura dall’elenco mobile e conferma l’approvazione. Mostra lo stato **Autorizzato** e la notifica in entrambe le sessioni, poi apri la disposizione su ciascuna.
4. Nel terminale configurato per lo stesso database, imposta `$env:PaymentWorker__Simulation = 'Success'` ed esegui `dotnet run --project src/CondoPaymentManager.Worker -- process`.
5. Attendi **Eseguito** in entrambe le sessioni e mostra il riferimento del provider simulato, gli eventi e la voce **Notifiche**. Ripeti `process` e verifica che riferimento e storico restino invariati.
6. Registra e approva una seconda fattura già dovuta. Usa la modalità `Reject`, esegui `process` e mostra la notifica di rifiuto e lo stato **Rifiutato**.
7. Registra e approva un’altra fattura già dovuta. Imposta `TimeoutAfterAcceptance` ed esegui `process`. Attendi **Esito incerto** in entrambe le sessioni. Interrompi la connessione della sessione mobile, imposta la modalità `Success` ed esegui `dotnet run --project src/CondoPaymentManager.Worker -- reconcile`. Osserva l’aggiornamento su desktop.
8. Ripristina la connessione mobile e apri **Notifiche**. Verifica una sola voce per l’esito recuperato, il collegamento alla disposizione e la cronologia della riconciliazione. Se il JWT è scaduto, accedi nuovamente e verifica lo stesso storico.
9. Apri **Notifiche** su entrambi i dispositivi. Apri una notifica da desktop e verifica che l’etichetta **Da leggere** scompaia anche su mobile e che entrambi i contatori diminuiscano. Ripeti la prova con mobile disconnesso da SignalR e verifica il riallineamento alla riconnessione.
