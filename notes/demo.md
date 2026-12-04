# Note operative — scenario dimostrativo

Durata obiettivo: 5–7 minuti. La seguente procedura è prevista, non ancora eseguibile.

1. Avviare ambiente locale e dati seed: un amministratore, due condomini, tre fornitori, cinque fatture non approvate. Aprire portale desktop e finestra browser stretta (vista mobile, non app nativa).
2. Mostrare le anagrafiche, registrare dal portale una fattura da EUR 450 con scadenza odierna; ricaricarla/visualizzarla sul mobile.
3. Approvare la fattura dal mobile; mostrare pagamento autorizzato nel portale.
4. Avviare da terminale il worker (contratto CLI previsto): `dotnet run --project src/CondoPaymentManager.Worker -- payments process --scenario success`.
5. Mostrare riferimento simulato, stato Executed, evento e notifica in entrambe le finestre.
6. Ripetere il comando: nessuna nuova transazione mock per quel pagamento.
7. Se utile, creare una seconda fattura e usare `--scenario timeout-after-accept`; mostrare Unknown, poi `payments reconcile` per recuperare l'esito senza reinvio.

Il seed non deve includere altri job autorizzati e dovuti durante lo scenario. I comandi dovranno essere confermati e aggiornati in M4. Preparare reset deterministico e una registrazione video solo dopo il completamento. Non presentare schermate o log fittizi come risultati reali.
