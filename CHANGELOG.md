# Changelog

## v0.2.1

- ACE poate folosi un motor Xbox Series **Enhanced** dintr-un dosar ales din **Setări → Randare Xbox Series**. Bara de stare arată motorul folosit în sesiunea curentă.
- Contorul FPS al motorului Standard pornește ascuns și folosește un font mai mic. `F9` îl comută, iar `F10` deschide setările.
- Motorul Standard păstrează calea `VICTORY_BCPACK_TABLES` în timpul lansării.
- Versiunea aplicației apare în **Ajutor → Despre ACE…**.

## v0.2.0

- Adăugată sursa motorului standard Xbox Series și comanda de compilare `./build-windows.ps1 -IncludeXboxSeries`.
- **Pornește jocul** se activează pentru titlurile Xbox Series detectate când componenta este prezentă. ACE deschide sesiunea în fereastra de joc și păstrează jurnalele accesibile din **Ajutor**.
- Tabelele BCPack se încarcă dintr-un fișier furnizat separat. Pachetul sursă conține codul motorului și păstrează licența acestuia.
- Arhiva portabilă include motorul Xbox Series standard, componenta PSP cu fișierele de sistem și componenta PlayStation 2. Pentru PS2 se folosește BIOS-ul extras din consola utilizatorului.

## v0.1.0

- Prima distribuție portabilă pentru Windows x64, cu bibliotecă de jocuri, motor NES integrat și suport pentru componentele PSP și PS2.
- Dosarele Xbox Series pot fi detectate și organizate în bibliotecă.
