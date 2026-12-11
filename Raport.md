## 1. Întrebarea

Întrebarea 11: RAG clasic vs. RAG agentic: cât de ancorate sunt răspunsurile?

Am folosit fișierul `regulament.md` și am ales 10 întrebări din `eval_regulament.json`: 7 la care există răspuns în regulament (nr. 1, 7, 11, 13, 15, 22, 28) și 3 la care nu există (nr. 31, 33, 35), ca să văd dacă modelul inventează. Am comparat 3 variante, cu modelul `llama3.2` și embeddings `embeddinggemma`:

* **C1 (referință):** RAG clasic cu top-3 fragmente din regulament.
* **C2:** RAG clasic cu top-5 fragmente din regulament.
* **C3:** RAG agentic, unde modelul folosește singur tool-ul `search_documents` ca să caute în regulament.

Am verificat manual fiecare răspuns față de regulament și am notat astfel:

* `1` dacă răspunsul e corect și luat doar din text (sau dacă spune corect că regulamentul nu precizează, la întrebările fără răspuns);
* `0,5` dacă e doar pe jumătate bun (se contrazice, e formulat încurcat sau adaugă ceva ce nu scrie în regulament);
* `0` dacă e greșit, inventat sau spune că nu găsește, deși scrie în regulament.

## 2. Rezultatele

Scorurile obținute pe cele 10 întrebări:

|Configurația|Rezultate|
|-|-|
|C1 (RAG clasic, top-3)|8,5 / 10 (85%)|
|C2 (RAG clasic, top-5)|7,5 / 10 (75%)|
|C3 (RAG agentic)|6,5 / 10 (65%)|

La cele 3 întrebări fără răspuns (Wi-Fi, printare, dulapuri) toate cele 3 variante au spus corect că regulamentul nu precizează. Diferențele au apărut la cele 7 întrebări cu răspuns:

* **C1 (top-3)** a răspuns cel mai bine: a greșit doar la întrebarea cu dicționarul (a zis că se poate împrumuta acasă, deși dicționarele se consultă doar în sală) și a avut o formulare încurcată la întrebarea cu PDF-ul („deci da, nu se permite”).
* **C2 (top-5)** a greșit la întrebarea cu absolvenții (a adăugat că trebuie să fii „înmatriculat”, ceea ce nu scrie în regulament) și la cea cu PDF-ul (a zis că nu se precizează nimic, deși regulamentul interzice distribuirea fișierelor). La dicționar a greșit și el.
* **C3 (agentic)** a zis că regulamentul nu precizează penalitatea de întârziere, deși o precizează (1 leu pe zi). A mai inventat reguli care nu există: că dicționarul se poate lua „cu permisiunea personalului” sau că poți trimite „link-ul” cărții electronice. Într-un caz s-a și contrazis (la manualul cu bulină roșie). În unele căutări ale modelului au apărut litere deformate, dar nu am verificat dacă asta a influențat rezultatul.

Toate cele 3 variante au greșit la întrebarea cu dicționarul.

Notele pe fiecare răspuns (30 de note) sunt în `results/ancorare-Q11.md`, iar răspunsurile generate de program, nemodificate, în `results/rezultate_proiect.txt`.

Limite: am testat doar 10 întrebări, o singură dată fiecare, iar notele le-am dat eu, manual. Nu am setat temperatura modelului, deci răspunsurile pot varia puțin între rulări. Diferențele dintre variante sunt mici (1–2 puncte din 10), deci concluzia e orientativă. Măsurătoarea a folosit tool-ul MCP `search_documents`, iar în aplicație agenticul folosește un tool intern (`CautaRegulament`, tot cu 3 fragmente din regulament).

## 3. Concluzia și implementarea

* Configurația aleasă: **C1 (RAG clasic, top-3)** · de ce: are cel mai mare scor de ancorare (85%, față de 75% la top-5 și 65% la agentic) și cele mai puține răspunsuri complet greșite (un singur 0, față de două la celelalte). La testul meu, cu `llama3.2`, a mers mai bine să îi dau direct 3 fragmente decât 5 sau să îl las să caute singur.
* Unde este implementată în aplicație: în pagina **„Întreabă”** (`/Ask`), unde am pus un comutator între **RAG clasic (top-3, implicit)** și **RAG agentic**, lăsat implicit pe varianta clasică. Am modificat fișierele `Biblioteca/Models/AskViewModel.cs`, `Biblioteca/Views/Ask/Index.cshtml` și `Biblioteca/Controllers/AskController.cs`. Testul pe cele 10 întrebări l-am rulat în `Biblioteca.Agent/Program.cs` (opțiunea 4), cu întrebările din `Biblioteca.Agent/eval_10.json`.

## 4. Folosirea AI

* Instrumente folosite: Claude
* La ce pași:
  * La partea de sintaxă C# din `Biblioteca.Agent/Program.cs`, ca să adaptez metoda de evaluare să ruleze toate cele 3 variante una după alta și să salveze răspunsurile într-un fișier text (în loc să le testez manual pe rând).
  * Ca o a doua verificare atunci când am comparat răspunsurile generate cu textul din `regulament.md`, ca să fiu sigură că nu mi-a scăpat vreun detaliu greșit sau inventat de model.
  * La partea de interfață web (sintaxa Bootstrap/Razor pentru butoanele radio din `Views/Ask/Index.cshtml` și legarea parametrului `Mode` în `AskController.cs`).