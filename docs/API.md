# Dokumentacja API – Forum Wędkarskie

REST API forum: konta i logowanie, posty, komentarze, oceny, zgłoszenia i moderacja. Dane wysyłamy i odbieramy w formacie JSON (wyjątek: przesyłanie i pobieranie awatara).

| | |
|---|---|
| Adres lokalny | `http://localhost:5211` |
| Swagger UI (tylko Development) | `http://localhost:5211/swagger` |
| Specyfikacja OpenAPI (tylko Development) | `http://localhost:5211/openapi/v1.json` |
| Dozwolony frontend (CORS) | `http://localhost:4200` |

## Spis treści

1. [Lista endpointów](#1-lista-endpointów)
2. [Szybki start](#2-szybki-start)
3. [Uwierzytelnianie i sesje](#3-uwierzytelnianie-i-sesje)
4. [Role i uprawnienia](#4-role-i-uprawnienia)
5. [Zasady wspólne](#5-zasady-wspólne): daty, błędy, kody HTTP, limity żądań
6. [Logowanie i rejestracja](#6-logowanie-i-rejestracja)
7. [Konto](#7-konto)
8. [Weryfikacja dwuetapowa (2FA)](#8-weryfikacja-dwuetapowa-2fa)
9. [Profil](#9-profil)
10. [Posty i kategorie](#10-posty-i-kategorie)
11. [Komentarze](#11-komentarze)
12. [Oceny i reputacja](#12-oceny-i-reputacja)
13. [Zgłoszenia](#13-zgłoszenia)
14. [Moderacja](#14-moderacja)
15. [Konfiguracja](#15-konfiguracja)
16. [Czego API nie obsługuje](#16-czego-api-nie-obsługuje)

---

## 1. Lista endpointów

Dostęp: **publiczny** – bez logowania, **zalogowany** – dowolna rola, **moderator** – rola `moderator` lub `admin`.

| Metoda | Ścieżka | Dostęp | Opis |
|---|---|---|---|
| POST | [`/api/auth/register`](#post-apiauthregister) | publiczny | Rejestracja |
| POST | [`/api/auth/login`](#post-apiauthlogin) | publiczny | Logowanie |
| POST | [`/api/auth/login/2fa`](#post-apiauthlogin2fa) | publiczny | Drugi krok logowania (kod z maila) |
| POST | [`/api/auth/refresh`](#post-apiauthrefresh) | publiczny (ciasteczko) | Nowy access token |
| POST | [`/api/auth/logout`](#post-apiauthlogout) | publiczny (ciasteczko lub token) | Wylogowanie |
| GET | [`/api/account`](#get-apiaccount) | zalogowany | E-mail i stan 2FA |
| POST | [`/api/account/password`](#post-apiaccountpassword) | zalogowany | Zmiana hasła |
| POST | [`/api/account/email`](#post-apiaccountemail) | zalogowany | Zmiana adresu e-mail |
| POST | [`/api/account/2fa/setup`](#post-apiaccount2fasetup) | zalogowany | Włączanie 2FA: wysłanie kodu |
| POST | [`/api/account/2fa/setup/confirm`](#post-apiaccount2fasetupconfirm) | zalogowany | Włączanie 2FA: potwierdzenie |
| POST | [`/api/account/2fa/disable`](#post-apiaccount2fadisable) | zalogowany | Wyłączenie 2FA |
| GET | [`/api/profile`](#get-apiprofile) | zalogowany | Własny profil |
| PUT | [`/api/profile`](#put-apiprofile) | zalogowany | Zmiana nicku i opisu |
| POST | [`/api/profile/avatar`](#post-apiprofileavatar) | zalogowany | Przesłanie awatara |
| GET | [`/api/profile/avatar/{userId}`](#get-apiprofileavataruserid) | publiczny | Obraz awatara |
| GET | [`/api/profile/posts`](#get-apiprofileposts) | zalogowany | Własne posty |
| GET | [`/api/profile/comments`](#get-apiprofilecomments) | zalogowany | Własne komentarze |
| GET | [`/api/posts`](#get-apiposts) | publiczny | Lista postów ze stronicowaniem |
| POST | [`/api/posts`](#post-apiposts) | zalogowany | Nowy post |
| GET | [`/api/posts/{id}`](#get-apipostsid) | publiczny | Jeden post |
| GET | [`/api/posts/categories`](#get-apipostscategories) | publiczny | Lista kategorii |
| GET | [`/api/posts/{postId}/comments`](#get-apipostspostidcomments) | publiczny | Komentarze pod postem |
| POST | [`/api/posts/{postId}/comments`](#post-apipostspostidcomments) | zalogowany | Nowy komentarz |
| PUT | [`/api/posts/{postId}/vote`](#put-apipostspostidvote) | zalogowany | Ocena posta |
| DELETE | [`/api/posts/{postId}/vote`](#delete-apipostspostidvote) | zalogowany | Wycofanie oceny posta |
| PUT | [`/api/comments/{commentId}/vote`](#put-apicommentscommentidvote) | zalogowany | Ocena komentarza |
| DELETE | [`/api/comments/{commentId}/vote`](#delete-apicommentscommentidvote) | zalogowany | Wycofanie oceny komentarza |
| GET | [`/api/users/{userId}/reputation`](#get-apiusersuseridreputation) | publiczny | Reputacja użytkownika |
| POST | [`/api/reports`](#post-apireports) | zalogowany | Zgłoszenie treści |
| GET | [`/api/reports`](#get-apireports) | moderator | Lista zgłoszeń |
| PATCH | [`/api/reports/{id}/status`](#patch-apireportsidstatus) | moderator | Rozpatrzenie zgłoszenia |
| PATCH | [`/api/reports/{id}/remove-content`](#patch-apireportsidremove-content) | moderator | Usunięcie zgłoszonej treści |
| GET | [`/api/moderation/sanction-types`](#get-apimoderationsanction-types) | moderator | Rodzaje sankcji |
| GET | [`/api/moderation/users`](#get-apimoderationusers) | moderator | Użytkownicy i ich aktywne sankcje |
| GET | [`/api/moderation/users/{userId}/sanctions`](#get-apimoderationusersuseridsanctions) | moderator | Historia sankcji użytkownika |
| POST | [`/api/moderation/users/{userId}/sanctions`](#post-apimoderationusersuseridsanctions) | moderator | Nałożenie sankcji |
| DELETE | [`/api/moderation/sanctions/{id}`](#delete-apimoderationsanctionsid) | moderator | Cofnięcie sankcji |

Wielkość liter w ścieżkach nie ma znaczenia (Swagger pokazuje `/api/Reports`, działa też `/api/reports`).

---

## 2. Szybki start

```bash
# 1. Rejestracja. Od razu loguje i zwraca accessToken; refresh token trafia do pliku cookies.txt
curl -c cookies.txt -H "Content-Type: application/json" \
  -d '{"username":"jan_kowalski","email":"jan@example.com","password":"Haslo1234"}' \
  http://localhost:5211/api/auth/register

# 2. Wklej accessToken z odpowiedzi
TOKEN="eyJhbGciOi..."

# 3. Żądanie wymagające logowania
curl -H "Authorization: Bearer $TOKEN" http://localhost:5211/api/account

# 4. Po 15 minutach: nowy accessToken na podstawie ciasteczka
curl -b cookies.txt -c cookies.txt -X POST http://localhost:5211/api/auth/refresh
```

W Swaggerze: wywołaj `/api/auth/login`, skopiuj `accessToken`, kliknij **Authorize** i wklej go bez słowa `Bearer`.

---

## 3. Uwierzytelnianie i sesje

Logowanie daje dwa tokeny:

| Token | Gdzie | Ważność | Do czego |
|---|---|---|---|
| **Access token** (JWT) | pole `accessToken` w odpowiedzi | 15 minut | nagłówek `Authorization: Bearer <token>` |
| **Refresh token** | ciasteczko `forum_refresh` | 7 dni od ostatniego użycia | wyłącznie `POST /api/auth/refresh` i `/logout` |

Ciasteczko ma atrybuty `HttpOnly`, `SameSite=Strict`, `Path=/api/auth`, a poza środowiskiem Development także `Secure`. JavaScript go nie odczyta, więc w przeglądarce żądania do `/api/auth/*` trzeba wysyłać z dołączaniem ciasteczek (`withCredentials: true` w Angularze, `credentials: "include"` w `fetch`).

**Typowy przebieg**

1. `POST /api/auth/login` zwraca access token i ustawia ciasteczko. Jeśli konto ma 2FA, najpierw zwraca `challengeId`, a tokeny daje dopiero `POST /api/auth/login/2fa`.
2. Każde kolejne żądanie ma nagłówek `Authorization`.
3. Po odpowiedzi `401` z chronionego endpointu (albo po odświeżeniu strony) klient woła `POST /api/auth/refresh` i powtarza żądanie z nowym tokenem.

**Warto wiedzieć**

- Każde odświeżenie wymienia refresh token na nowy. Ponowne użycie starego traktujemy jako kradzież i kończymy całą sesję.
- Ważny podpis tokenu nie wystarcza: przy każdym żądaniu sprawdzamy w bazie, czy sesja jest aktywna. Dlatego wylogowanie, ban, zmiana hasła (dla pozostałych urządzeń) i zmiana roli unieważniają token od razu.

---

## 4. Role i uprawnienia

| Rola | Uprawnienia |
|---|---|
| `user` | Posty, komentarze, oceny, zgłoszenia, własne konto. Tę rolę dostaje każdy nowo zarejestrowany. |
| `moderator` | To, co `user`, oraz obsługa zgłoszeń i sankcje wobec zwykłych użytkowników. |
| `admin` | To, co `moderator`, oraz sankcje wobec moderatorów. |

Administratora nie może ukarać nikt. Nikt nie może też ukarać siebie ani cofnąć własnej sankcji.

**Skutki sankcji**

| Rodzaj | Skutek |
|---|---|
| `Mute` (wyciszenie) | Można czytać, ale tworzenie postów, komentarzy i ocenianie zwraca `403`. |
| `Ban` | Wszystkie sesje są kończone, a logowanie zwraca `401` z informacją o blokadzie. |

---

## 5. Zasady wspólne

### Format danych

- Nazwy pól są w `camelCase`, identyfikatory to GUID-y.
- Wartości wyliczeniowe to tekst, np. `"Pending"`, `"Spam"`, `"Mute"`.
- Usunięte posty i komentarze zostają w bazie, ale API ich nie zwraca. Wyjątkiem są zgłoszenia, w których moderator nadal widzi treść.

### Daty

Wszystkie daty są w **UTC** i kończą się na `Z`, np. `2027-01-02T15:22:58.6156867Z`. W JavaScripcie wystarczy `new Date(...)`: przeglądarka sama przeliczy datę na czas lokalny użytkownika.

### Format błędów

Są trzy formaty. Zależą od endpointu i od miejsca, w którym żądanie zostało odrzucone.

**1. Pole `error`** – `/api/auth`, `/api/account`, `/api/reports`, `/api/moderation`, oceny i reputacja:

```json
{ "error": "Nieprawidłowy login lub hasło." }
```

**2. Pole `message`** – `/api/posts`, komentarze, `/api/profile`:

```json
{ "message": "Nie znaleziono posta." }
```

**3. Błąd walidacji (ProblemDetails)** – gdy żądanie nie przeszło automatycznej walidacji pól, ma niepoprawny JSON albo zły typ parametru. Status `400`, `Content-Type: application/problem+json`:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": {
    "Email": ["Nieprawidłowy adres e-mail."],
    "Password": [
      "Hasło musi mieć co najmniej 8 znaków.",
      "Hasło musi zawierać co najmniej jedną literę i jedną cyfrę."
    ]
  },
  "traceId": "00-d3c75d16e94f57a1ae2a120c22c2e2f2-12057dec2f1a68ab-00"
}
```

### Kody HTTP

| Kod | Znaczenie |
|---|---|
| `200` | Sukces |
| `201` | Utworzono post lub komentarz |
| `202` | Wysłano kod na e-mail; powtórz żądanie z kodem |
| `204` | Sukces bez treści |
| `400` | Niepoprawne dane |
| `401` | Brak tokenu, token nieważny albo nieudane logowanie |
| `403` | Brak uprawnień (zła rola, wyciszenie, próba oceny własnej treści) |
| `404` | Nie znaleziono |
| `405` | Ścieżka istnieje, ale nie obsługuje tej metody |
| `409` | Konflikt, np. zajęty nick lub powtórne zgłoszenie |
| `415` | Zły nagłówek `Content-Type` |
| `429` | Za dużo żądań; odczekaj `retryAfterSeconds` |

Odpowiedzi `401` z powodu braku lub nieważności tokenu oraz `403` z powodu złej roli nie mają treści. Nieistniejąca ścieżka zwraca `404` zalogowanym, a niezalogowanym `401`. Dotyczy to też ścieżki, w której zamiast GUID-a jest inny tekst.

Poniżej opisujemy tylko kody charakterystyczne dla danego endpointu. Na każdym endpoincie wymagającym logowania można dodatkowo dostać `401`, a na endpointach moderatora także `403`.

### Limity żądań

| Czego dotyczy | Limit | Liczony na |
|---|---|---|
| Rejestracja, logowanie i kod 2FA (łącznie) | 10 na minutę | adres IP |
| Zmiana hasła, zmiana e-maila i wyłączenie 2FA (łącznie) | 10 na 15 minut | użytkownika |
| Nowe posty i komentarze (łącznie) | 10 na minutę | użytkownika |
| Błędne hasła przy logowaniu, do dowolnych kont | 5 w 15 minut, potem blokada logowania | adres IP |
| Wysyłka kolejnego kodu tego samego rodzaju | co 60 sekund | użytkownika |

Przekroczenie trzech pierwszych limitów (ta odpowiedź ma też nagłówek `Retry-After`):

```json
{
  "error": "Zbyt wiele prób. Spróbuj ponownie za chwilę.",
  "message": "Zbyt wiele prób. Spróbuj ponownie za chwilę.",
  "retryAfterSeconds": 60
}
```

Blokada logowania i zbyt częste wysyłanie kodów (bez nagłówka `Retry-After`):

```json
{
  "error": "Zbyt wiele nieudanych prób logowania z tego adresu. Spróbuj ponownie później.",
  "retryAfterSeconds": 900
}
```

Blokada obejmuje adres IP, a nie konto, i udane logowanie jej nie skraca. Przy pracy na localhost wszyscy mają ten sam adres, więc blokada dotyczy wtedy wszystkich kont.

### Kody z maila

Kod ma 6 cyfr, jest ważny 10 minut i działa raz. Po 5 błędnych próbach trzeba wysłać nowy. Nowy kod unieważnia poprzedni tego samego rodzaju. Gdy backend nie ma skonfigurowanego `Smtp:Host`, kod pojawia się w konsoli backendu zamiast w mailu.

---

## 6. Logowanie i rejestracja

### POST /api/auth/register

Tworzy konto z rolą `user` i od razu loguje.

| Pole | Typ | Wymagane | Zasady |
|---|---|---|---|
| `username` | string | tak | 3–30 znaków: litery bez polskich znaków, cyfry, `_` |
| `email` | string | tak | poprawny adres, do 255 znaków |
| `password` | string | tak | min. 8 znaków, co najmniej jedna litera i jedna cyfra, najwyżej 72 bajty |

```json
{ "username": "jan_kowalski", "email": "jan@example.com", "password": "Haslo1234" }
```

**`200`** – ustawia też ciasteczko `forum_refresh`:

```json
{
  "accessToken": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
  "expiresAt": "2027-01-02T15:37:57.8718023Z",
  "userId": "c9a4f4bb-de9c-4120-92a4-31697ed421a0",
  "username": "jan_kowalski",
  "role": "user"
}
```

| Kod | Kiedy |
|---|---|
| `400` | Błąd walidacji |
| `409` | Nick lub e-mail jest zajęty |
| `429` | Limit żądań |

### POST /api/auth/login

| Pole | Typ | Wymagane | Zasady |
|---|---|---|---|
| `login` | string | tak | nick albo e-mail, wielkość liter bez znaczenia |
| `password` | string | tak | |

```json
{ "login": "jan_kowalski", "password": "Haslo1234" }
```

**`200`, konto bez 2FA** – taka sama odpowiedź jak przy rejestracji.

**`200`, konto z 2FA** – hasło jest poprawne, a kod został wysłany na e-mail. Tokenów jeszcze nie ma:

```json
{
  "challengeId": "2692b9e1-7e08-4897-ac3d-41e72c0e0406",
  "maskedEmail": "ja***@example.com",
  "requiresTwoFactor": true
}
```

| Kod | Kiedy |
|---|---|
| `401` | Zły login lub hasło (jeden komunikat dla obu), konto zbanowane albo nie udało się wysłać kodu |
| `429` | Limit żądań, blokada adresu IP albo kod wysłany mniej niż 60 s temu |

### POST /api/auth/login/2fa

| Pole | Typ | Wymagane | Zasady |
|---|---|---|---|
| `challengeId` | GUID | tak | z odpowiedzi `/login` |
| `code` | string | tak | 6 cyfr |

```json
{ "challengeId": "2692b9e1-7e08-4897-ac3d-41e72c0e0406", "code": "415026" }
```

**`200`** – taka sama odpowiedź jak przy rejestracji, razem z ciasteczkiem.

| Kod | Kiedy |
|---|---|
| `400` | Kod nie ma 6 cyfr |
| `401` | Zły, zużyty lub wygasły kod, np. `Nieprawidłowy kod weryfikacyjny. Pozostałe próby: 4.` |
| `429` | Limit żądań |

### POST /api/auth/refresh

Bez treści żądania; potrzebne jest ciasteczko `forum_refresh`.

| Kod | Kiedy |
|---|---|
| `200` | Nowy access token i nowe ciasteczko; odpowiedź taka jak przy rejestracji |
| `204` | Nie ma ciasteczka, czyli użytkownik nie jest zalogowany |
| `401` | Sesja wygasła lub została zakończona; ciasteczko zwykle jest usuwane |

Gdy dwie karty odświeżą sesję w tej samej chwili, jedna z nich dostanie `401` z tekstem `Sesja została odświeżona w innej karcie. Spróbuj ponownie.` Ciasteczko wtedy zostaje i wystarczy ponowić żądanie.

### POST /api/auth/logout

Bez treści żądania. Kończy sesję wskazaną przez ciasteczko lub access token i usuwa ciasteczko. Zawsze zwraca **`204`**, także gdy nikt nie był zalogowany.

---

## 7. Konto

### GET /api/account

**`200`**

```json
{ "email": "jan@example.com", "twoFactorEnabled": false }
```

### POST /api/account/password

| Pole | Typ | Wymagane | Zasady |
|---|---|---|---|
| `currentPassword` | string | tak | |
| `newPassword` | string | tak | jak przy rejestracji; musi różnić się od obecnego |
| `code` | string | tylko przy włączonym 2FA | 6 cyfr |

Bez 2FA wystarczy jedno żądanie. Z włączonym 2FA potrzebne są dwa:

1. Żądanie bez `code` wysyła kod i zwraca **`202`**:

```json
{
  "maskedEmail": "ja***@example.com",
  "maskedCurrentEmail": null,
  "requiresCurrentEmailCode": false,
  "requiresCode": true
}
```

2. To samo żądanie z polem `code` zmienia hasło.

**`200`**

```json
{ "message": "Hasło zostało zmienione. Wylogowano pozostałe urządzenia." }
```

Bieżąca sesja działa dalej, a na e-mail trafia powiadomienie.

| Kod | Kiedy |
|---|---|
| `400` | Błąd walidacji, złe obecne hasło, nowe hasło takie samo jak stare albo zły kod |
| `429` | Limit żądań albo kod wysłany mniej niż 60 s temu |

### POST /api/account/email

Zawsze wymaga kodu wysłanego na **nowy** adres, a przy włączonym 2FA także kodu wysłanego na **obecny**.

| Pole | Typ | Wymagane | Zasady |
|---|---|---|---|
| `newEmail` | string | tak | poprawny adres, do 255 znaków |
| `password` | string | tak | obecne hasło |
| `newEmailCode` | string | w drugim żądaniu | 6 cyfr |
| `currentEmailCode` | string | w drugim żądaniu, przy włączonym 2FA | 6 cyfr |

1. Żądanie bez kodów wysyła je i zwraca **`202`**. Przykład dla konta z 2FA:

```json
{
  "maskedEmail": "no***@example.com",
  "maskedCurrentEmail": "ja***@example.com",
  "requiresCurrentEmailCode": true,
  "requiresCode": true
}
```

2. Żądanie z kompletem kodów zmienia adres. **`200`**:

```json
{ "email": "nowy@example.com", "twoFactorEnabled": true }
```

Jeśli brakuje choć jednego z wymaganych kodów, żądanie jest traktowane jak pierwsze i wysyła nowe kody. Pomyłka w jednym kodzie nie zużywa drugiego.

| Kod | Kiedy |
|---|---|
| `400` | Błąd walidacji, złe hasło, adres taki sam jak obecny albo zły kod |
| `409` | Adres należy do innego konta |
| `429` | Limit żądań albo kod wysłany mniej niż 60 s temu |

---

## 8. Weryfikacja dwuetapowa (2FA)

Po włączeniu logowanie wymaga kodu wysłanego na e-mail.

### POST /api/account/2fa/setup

Bez treści żądania. Wysyła kod na adres konta i zwraca **`202`** (odpowiedź jak w [zmianie hasła](#post-apiaccountpassword)).

| Kod | Kiedy |
|---|---|
| `400` | 2FA jest już włączone albo nie udało się wysłać maila |
| `429` | Kod wysłany mniej niż 60 s temu |

### POST /api/account/2fa/setup/confirm

```json
{ "code": "415026" }
```

**`200`**

```json
{ "email": "jan@example.com", "twoFactorEnabled": true }
```

**`400`** – zły, zużyty lub wygasły kod albo 2FA jest już włączone.

### POST /api/account/2fa/disable

| Pole | Typ | Wymagane | Zasady |
|---|---|---|---|
| `password` | string | tak | obecne hasło |
| `code` | string | w drugim żądaniu | 6 cyfr |

Pierwsze żądanie, bez `code`, wysyła kod i zwraca **`202`**. Drugie, z kodem, wyłącza 2FA i zwraca **`200`**:

```json
{ "email": "jan@example.com", "twoFactorEnabled": false }
```

| Kod | Kiedy |
|---|---|
| `400` | 2FA jest już wyłączone, złe hasło albo zły kod |
| `429` | Limit żądań albo kod wysłany mniej niż 60 s temu |

---

## 9. Profil

### GET /api/profile

**`200`**

```json
{
  "id": "c9a4f4bb-de9c-4120-92a4-31697ed421a0",
  "username": "jan_kowalski",
  "bio": "Łowię na spinning.",
  "avatarFilename": "01a1843f39d343f6b95f263f49cae58c.png"
}
```

`bio` i `avatarFilename` mogą mieć wartość `null`. Sam obraz pobiera się z [`/api/profile/avatar/{userId}`](#get-apiprofileavataruserid).

### PUT /api/profile

| Pole | Typ | Wymagane | Zasady |
|---|---|---|---|
| `username` | string | tak | jak przy rejestracji |
| `bio` | string | nie | do 500 znaków; **pominięcie czyści opis** |

```json
{ "username": "jan_kowalski", "bio": "Łowię na spinning." }
```

**`200`** – zaktualizowany profil, pola jak w `GET /api/profile`.

| Kod | Kiedy |
|---|---|
| `400` | Niepoprawny nick albo za długi opis |
| `409` | Nick jest zajęty (także przez usunięte konto) |

### POST /api/profile/avatar

Żądanie `multipart/form-data` z jednym polem **`File`**. Dozwolone formaty: JPG, PNG, WebP (sprawdzana jest zawartość pliku, nie rozszerzenie). Maksymalny rozmiar to 2 MB. Poprzedni awatar jest usuwany.

```bash
curl -H "Authorization: Bearer $TOKEN" -F "File=@awatar.png" \
  http://localhost:5211/api/profile/avatar
```

**`200`**

```json
{
  "message": "Awatar został pomyślnie zmieniony.",
  "avatarFilename": "01a1843f39d343f6b95f263f49cae58c.png"
}
```

**`400`** – brak pliku, plik większy niż 2 MB albo niedozwolony format. Gdy całe żądanie przekracza 3 000 000 bajtów, błąd ma format ProblemDetails.

### GET /api/profile/avatar/{userId}

**`200`** – plik graficzny (`image/jpeg`, `image/png` lub `image/webp`) z nagłówkiem `Cache-Control: no-store`.
**`404`** – użytkownik nie istnieje albo nie ma awatara.

### GET /api/profile/posts

Wszystkie własne posty, od najnowszych, bez stronicowania. **`200`**

```json
[
  {
    "id": "cded6322-16d9-450a-95e3-fd06cb15c21c",
    "title": "Szczupak na Zegrzu",
    "createdAt": "2027-01-02T15:22:58.6156867Z",
    "category": "Spinning",
    "score": 0
  }
]
```

### GET /api/profile/comments

Wszystkie własne komentarze, od najnowszych, bez stronicowania. Komentarze pod usuniętymi postami są pomijane. **`200`**

```json
[
  {
    "id": "fb50605e-9511-44ac-bfb4-9325c49a6529",
    "content": "Gratulacje!",
    "createdAt": "2027-01-02T15:22:58.6411944Z",
    "postId": "cded6322-16d9-450a-95e3-fd06cb15c21c",
    "postTitle": "Szczupak na Zegrzu",
    "score": 0
  }
]
```

---

## 10. Posty i kategorie

### GET /api/posts

Kolejność: najpierw przypięte, potem od najnowszych.

| Parametr | Typ | Domyślnie | Opis |
|---|---|---|---|
| `search` | string | – | Szuka tekstu w tytule i treści; wielkość liter bez znaczenia, także polskich |
| `categoryId` | GUID | – | Tylko posty z tej kategorii |
| `page` | int | `1` | Numer strony, od 1 |
| `pageSize` | int | `10` | Tylko `10`, `20` albo `50` |

Przykład: `GET /api/posts?search=wobler&page=1&pageSize=10`

**`200`**

```json
{
  "items": [
    {
      "id": "00000005-0000-4000-8000-000000000002",
      "title": "Jakie woblery na szczupaka jesienią?",
      "content": "Wchodzi chłodny sezon i szukam sprawdzonych woblerów na szczupaka...",
      "createdAt": "2026-12-03T15:22:52.1830185Z",
      "isPinned": false,
      "isLocked": false,
      "author": "spinningowiec",
      "authorId": "00000001-0000-4000-8000-000000000005",
      "authorAvatarFilename": null,
      "category": "Spinning",
      "comments": 4,
      "upvotes": 5,
      "downvotes": 1,
      "score": 4,
      "myVote": null
    }
  ],
  "totalCount": 1,
  "page": 1,
  "pageSize": 10
}
```

| Pole | Opis |
|---|---|
| `content` | Najwyżej **300 pierwszych znaków**; pełną treść zwraca `GET /api/posts/{id}` |
| `comments` | Liczba komentarzy |
| `isLocked` | `true` oznacza, że nie można dodawać komentarzy |
| `score` | `upvotes - downvotes`, może być ujemne |
| `myVote` | `1`, `-1` albo `null`; dla niezalogowanych zawsze `null` |
| `totalCount` | Liczba wszystkich pasujących postów; liczba stron to `ceil(totalCount / pageSize)` |

Strona poza zakresem, nawet z bardzo dużym numerem, zwraca `200` z pustą listą `items`. **`400`** – `page` mniejsze od 1, niedozwolony `pageSize` albo niepoprawny `categoryId`.

### GET /api/posts/{id}

**`200`** – te same pola co na liście, ale z pełną treścią i dodatkowym polem `updatedAt`.
**`404`** – post nie istnieje albo został usunięty.

### GET /api/posts/categories

**`200`**

```json
[
  {
    "id": "00000002-0000-4000-8000-000000000002",
    "name": "Spinning",
    "description": "Łowienie na przynęty sztuczne: woblery, gumy, błystki."
  }
]
```

### POST /api/posts

| Pole | Typ | Wymagane | Zasady |
|---|---|---|---|
| `title` | string | tak | do 200 znaków |
| `content` | string | tak | do 10 000 znaków |
| `categoryId` | GUID | tak | z listy kategorii |

```json
{
  "title": "Szczupak na Zegrzu",
  "content": "Wczoraj wieczorem 82 cm na woblera.",
  "categoryId": "00000002-0000-4000-8000-000000000002"
}
```

**`201`** – nagłówek `Location` wskazuje nowy post:

```json
{
  "id": "cded6322-16d9-450a-95e3-fd06cb15c21c",
  "title": "Szczupak na Zegrzu",
  "content": "Wczoraj wieczorem 82 cm na woblera.",
  "categoryId": "00000002-0000-4000-8000-000000000002",
  "createdAt": "2027-01-02T15:22:58.6156867Z"
}
```

| Kod | Kiedy |
|---|---|
| `400` | Pusty lub za długi tytuł albo treść, nieistniejąca kategoria |
| `403` | Użytkownik jest wyciszony |
| `429` | Limit żądań |

---

## 11. Komentarze

### GET /api/posts/{postId}/comments

Wszystkie komentarze od najstarszych, bez stronicowania. **`200`**

```json
[
  {
    "id": "00000006-0000-4000-8000-000000000004",
    "postId": "00000005-0000-4000-8000-000000000002",
    "content": "Jesienią najlepiej pracują u mnie woblery suspendujące.",
    "createdAt": "2026-12-04T15:22:52.1830185Z",
    "updatedAt": null,
    "author": "szczupakmarek",
    "authorId": "00000001-0000-4000-8000-000000000003",
    "authorAvatarFilename": "3f2a9c1e-5d7b-4a68-9e21-0b6c7d8e9f10.jpg",
    "upvotes": 3,
    "downvotes": 0,
    "score": 3,
    "myVote": null
  }
]
```

**`404`** – post nie istnieje albo został usunięty.

### POST /api/posts/{postId}/comments

| Pole | Typ | Wymagane | Zasady |
|---|---|---|---|
| `content` | string | tak | do 2 000 znaków |

```json
{ "content": "Gratulacje!" }
```

**`201`** – nowy komentarz; pola jak na liście, tylko bez `updatedAt`.

| Kod | Kiedy |
|---|---|
| `400` | Komentarz pusty lub za długi albo komentowanie posta jest zablokowane (`isLocked`) |
| `403` | Użytkownik jest wyciszony |
| `404` | Post nie istnieje |
| `429` | Limit żądań |

---

## 12. Oceny i reputacja

Każdy użytkownik ma jeden głos na post i na komentarz: `1` (👍) albo `-1` (👎). Ponowny `PUT` zmienia głos.

### PUT /api/posts/{postId}/vote

```json
{ "value": 1 }
```

**`200`** – aktualny stan ocen:

```json
{ "upvotes": 1, "downvotes": 0, "score": 1, "myVote": 1 }
```

| Kod | Kiedy |
|---|---|
| `400` | Wartość inna niż `1` i `-1` |
| `403` | Własny post albo użytkownik jest wyciszony |
| `404` | Post nie istnieje |
| `409` | Ten sam głos oddano równocześnie w innej karcie |

### DELETE /api/posts/{postId}/vote

Wycofuje głos. Zwraca **`200`** i stan ocen jak wyżej z `"myVote": null`, także gdy głosu nie było albo post nie istnieje.

### PUT /api/comments/{commentId}/vote

Działa tak samo jak ocena posta. `404` zwraca też dla komentarza pod usuniętym postem.

### DELETE /api/comments/{commentId}/vote

Działa tak samo jak wycofanie oceny posta.

### GET /api/users/{userId}/reputation

Reputacja to suma ocen (👍 minus 👎) wszystkich widocznych postów i komentarzy użytkownika. Może być ujemna. **`200`**

```json
{
  "userId": "c9a4f4bb-de9c-4120-92a4-31697ed421a0",
  "reputation": 0,
  "fromPosts": 0,
  "fromComments": 0
}
```

**`404`** – użytkownik nie istnieje.

---

## 13. Zgłoszenia

| Wartości `reason` | Znaczenie |
|---|---|
| `Spam` | Spam |
| `Abuse` | Treści obraźliwe |
| `OffTopic` | Nie na temat |
| `Illegal` | Treści niedozwolone |
| `Other` | Inne (wymaga opisu) |

| Wartości `status` | Znaczenie |
|---|---|
| `Pending` | Oczekuje |
| `Resolved` | Uznane |
| `Rejected` | Odrzucone |

### POST /api/reports

| Pole | Typ | Wymagane | Zasady |
|---|---|---|---|
| `postId` | GUID | jedno z dwóch | podaj dokładnie jedno: `postId` albo `commentId` |
| `commentId` | GUID | jedno z dwóch | |
| `reason` | string | tak | wartość z tabeli |
| `description` | string | przy `Other` | do 1000 znaków |

```json
{
  "postId": "cded6322-16d9-450a-95e3-fd06cb15c21c",
  "reason": "Spam",
  "description": "Reklama"
}
```

**`200`**

```json
{
  "id": "326800f5-dde7-46ef-a6ac-fe8a344a86b8",
  "reporterId": "3586306d-3d1f-41cd-91a6-e3c8cb071ad9",
  "reporterUsername": "anna_nowak",
  "postId": "cded6322-16d9-450a-95e3-fd06cb15c21c",
  "commentId": null,
  "reason": "Spam",
  "description": "Reklama",
  "status": "Pending",
  "createdAt": "2027-01-02T15:22:58.8014407Z",
  "reviewedById": null,
  "reviewedAt": null,
  "targetPostId": "cded6322-16d9-450a-95e3-fd06cb15c21c",
  "targetTitle": "Szczupak na Zegrzu",
  "targetContent": "Wczoraj wieczorem 82 cm na woblera."
}
```

`targetPostId` to post, w którym znajduje się zgłoszona treść. Przy zgłoszeniu komentarza `targetTitle` ma wartość `null`.

| Kod | Kiedy |
|---|---|
| `400` | Błąd walidacji albo zgłoszenie własnej treści |
| `404` | Post lub komentarz nie istnieje |
| `409` | Ta treść została już przez Ciebie zgłoszona |

### GET /api/reports

Wymaga roli moderatora. Parametr `status` jest opcjonalny, np. `GET /api/reports?status=Pending`.

**`200`** – tablica zgłoszeń (obiekty jak wyżej) od najnowszych. **`400`** – nieznany status.

### PATCH /api/reports/{id}/status

Wymaga roli moderatora. Zmienia tylko status, nie usuwa treści.

```json
{ "status": "Rejected" }
```

**`200`** – zaktualizowane zgłoszenie z uzupełnionymi `reviewedById` i `reviewedAt`.

| Kod | Kiedy |
|---|---|
| `400` | Status inny niż `Resolved` i `Rejected` |
| `404` | Zgłoszenie nie istnieje |

### PATCH /api/reports/{id}/remove-content

Wymaga roli moderatora. Bez treści żądania. Usuwa zgłoszony post lub komentarz i oznacza **wszystkie oczekujące** zgłoszenia tej treści jako `Resolved`. Zgłoszenie rozpatrzone wcześniej zachowuje swój status.

**`200`** – zgłoszenie. **`404`** – zgłoszenie nie istnieje.

---

## 14. Moderacja

Wszystkie endpointy wymagają roli `moderator` lub `admin`.

### GET /api/moderation/sanction-types

**`200`**

```json
[
  {
    "id": "00000004-0000-4000-8000-000000000003",
    "name": "Ban 7 dni",
    "kind": "Ban",
    "defaultDurationMinutes": 10080
  },
  {
    "id": "00000004-0000-4000-8000-000000000005",
    "name": "Ban permanentny",
    "kind": "Ban",
    "defaultDurationMinutes": null
  }
]
```

`kind` to `Mute` albo `Ban`. `defaultDurationMinutes: null` oznacza sankcję bezterminową.

### GET /api/moderation/users

Parametr `search` (opcjonalny) to fragment nicku. Wyniki są ułożone według nicku, bez stronicowania. **`200`**

```json
[
  {
    "id": "00000001-0000-4000-8000-000000000008",
    "username": "spamer99",
    "role": "user",
    "createdAt": "2026-12-18T15:22:52.1830185Z",
    "postCount": 0,
    "isMuted": false,
    "isBanned": true,
    "activeSanctions": [
      {
        "id": "00000007-0000-4000-8000-000000000002",
        "kind": "Ban",
        "reason": "Wielokrotny spam reklamowy mimo ostrzeżenia",
        "expiresAt": null
      }
    ]
  }
]
```

### GET /api/moderation/users/{userId}/sanctions

Wszystkie sankcje użytkownika, także wygasłe i cofnięte, od najnowszych. Dla nieznanego użytkownika zwraca pustą tablicę. **`200`**

```json
[
  {
    "id": "179ea353-9135-4eef-8b2d-a1f691e78f38",
    "typeName": "Wyciszenie 24h",
    "kind": "Mute",
    "reason": "Spam w komentarzach",
    "issuedBy": "mod_piotr",
    "startsAt": "2027-01-02T15:22:59.4592027Z",
    "expiresAt": "2027-01-02T16:22:59.4592027Z",
    "revokedAt": "2027-01-02T15:22:59.4774747Z",
    "revokedBy": "mod_piotr"
  }
]
```

### POST /api/moderation/users/{userId}/sanctions

| Pole | Typ | Wymagane | Zasady |
|---|---|---|---|
| `sanctionTypeId` | GUID | tak | z listy rodzajów sankcji |
| `reason` | string | tak | do 500 znaków |
| `durationMinutes` | int | nie | od 1 do 525 600 (rok); pominięte = czas domyślny danego rodzaju |

```json
{
  "sanctionTypeId": "00000004-0000-4000-8000-000000000001",
  "reason": "Spam w komentarzach",
  "durationMinutes": 60
}
```

**`200`**

```json
{
  "id": "179ea353-9135-4eef-8b2d-a1f691e78f38",
  "kind": "Mute",
  "reason": "Spam w komentarzach",
  "expiresAt": "2027-01-02T16:22:59.4592027Z"
}
```

| Kod | Kiedy |
|---|---|
| `400` | Błąd walidacji, nieznany rodzaj sankcji albo próba ukarania siebie |
| `403` | Brak uprawnień wobec tego użytkownika (patrz [Role](#4-role-i-uprawnienia)) |
| `404` | Użytkownik nie istnieje |

### DELETE /api/moderation/sanctions/{id}

Cofa sankcję. W historii zostaje informacja, kto i kiedy to zrobił. Po cofnięciu bana użytkownik musi zalogować się ponownie.

| Kod | Kiedy |
|---|---|
| `204` | Cofnięto |
| `403` | Własna sankcja albo brak uprawnień wobec tego użytkownika |
| `404` | Sankcja nie istnieje |
| `409` | Sankcja została już cofnięta |

---

## 15. Konfiguracja

Ustawienia mające wpływ na działanie API. Można je podać w `appsettings.json`, w user-secrets albo jako zmienne środowiskowe (`:` zamienia się na `__`, np. `Jwt__Key`).

| Ustawienie | Domyślnie | Opis |
|---|---|---|
| `Jwt:Key` | – | Klucz podpisujący tokeny, min. 32 bajty. Poza Development **wymagany**; w Development bez klucza losuje się nowy przy każdym starcie. Nie umieszczać w repozytorium. |
| `Jwt:ExpiresMinutes` | `15` | Ważność access tokenu |
| `Jwt:RefreshTokenDays` | `7` | Ważność refresh tokenu |
| `LoginProtection:MaxFailedAttempts` | `5` | Liczba błędnych haseł przed blokadą adresu IP |
| `LoginProtection:LockoutMinutes` | `15` | Czas blokady |
| `RateLimits:AuthPerMinute` | `10` | Rejestracja i logowanie, na adres IP |
| `RateLimits:PasswordChecksPer15Minutes` | `10` | Operacje wymagające hasła, na użytkownika |
| `RateLimits:WritesPerMinute` | `10` | Nowe posty i komentarze, na użytkownika |
| `TwoFactor:CodeLifetimeMinutes` | `10` | Ważność kodu z maila |
| `TwoFactor:MaxAttempts` | `5` | Liczba prób na jeden kod |
| `TwoFactor:ResendCooldownSeconds` | `60` | Odstęp między kodami |
| `SeedDemoData` | `false` | Dodanie danych przykładowych poza Development |
| `Smtp:Host`, `Port`, `Username`, `Password`, `From`, `FromName` | – | Serwer poczty. Hasła nie umieszczać w repozytorium. Pusty `Smtp:Host` = maile w konsoli backendu. |

**Dane początkowe.** Kategorie i rodzaje sankcji są dodawane przy starcie w każdym środowisku, jeśli ich tabele są puste. Dane przykładowe (konta, posty, komentarze) trafiają tylko do bazy bez użytkowników, w Development albo przy `SeedDemoData=true`. `compose.yaml` włącza tę opcję. Hasła kont przykładowych są znane, dlatego nie należy jej włączać na serwerze dostępnym z sieci.

---

## 16. Czego API nie obsługuje

Tych operacji nie ma w API, mimo że część powiązanych pól istnieje w bazie lub odpowiedziach:

- edycja i usuwanie własnych postów i komentarzy (`updatedAt` ma wartość tylko w części danych przykładowych, dla nowych treści jest zawsze `null`),
- przypinanie i blokowanie postów (`isPinned`, `isLocked`) oraz tagi,
- zmiana roli użytkownika i zarządzanie kategoriami,
- usunięcie konta i odzyskiwanie zapomnianego hasła,
- profil innego użytkownika (publiczne są tylko awatar i reputacja).
