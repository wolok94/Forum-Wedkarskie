using backend.Entities;
using backend.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace backend.Data;

public static class DatabaseSeeder
{
    private const string AdminHash = "$2b$12$YQcqxL7tby6v5wBz6An1K.Ufq4oamVWIVxdFq26dkkMlhAfHNSnx.";
    private const string ModeratorHash = "$2b$12$AkXY03SMfDp48WDImhWQxu4Vx7LvuIidOMNf0pYWe.kfv8/UoWXna";
    private const string UserHash = "$2b$12$np7.Df1wIhDHRZcPtyylxOr7EvEhtUed/Jv5Iqg9MnQvrPeSjTJ4y";
    private const string Code123456Hash = "$2b$12$NQOu7YkcmPpfHFhGjrk4v.EfC4TgtwGRITE3RTKs70ukSvHx0nAhW";
    private const string Code654321Hash = "$2b$12$oEAr0PL8eBLpLH3EiM9hhel0Ag.L99sKuS2pCfWKDhaj40hfLoQzm";
    private const string RefreshTokenHash = "$2b$12$lojXF8zcfhIE3MAMQA/EbelY7E7Z40zwWTVR1SPVs9TUgcll0SgCe";

    private const int GUser = 1, GCategory = 2, GTag = 3, GSanctionType = 4, GPost = 5,
        GComment = 6, GSanction = 7, GCode = 8, GSession = 9, GEvent = 10;

    private static Guid Id(int group, int n) => new($"{group:x8}-0000-4000-8000-{n:x12}");

    private static readonly Guid Admin = Id(GUser, 1);
    private static readonly Guid Moderator = Id(GUser, 2);
    private static readonly Guid Marek = Id(GUser, 3);
    private static readonly Guid Ania = Id(GUser, 4);
    private static readonly Guid Spinner = Id(GUser, 5);
    private static readonly Guid Tomek = Id(GUser, 6);
    private static readonly Guid Nowy = Id(GUser, 7);
    private static readonly Guid Spamer = Id(GUser, 8);
    private static readonly Guid Basia = Id(GUser, 9); 
    private static readonly Guid Bury = Id(GUser, 10);
    private static readonly Guid Usuniety = Id(GUser, 11);

    private static readonly Guid CatOgloszenia = Id(GCategory, 1);
    private static readonly Guid CatSpinning = Id(GCategory, 2);
    private static readonly Guid CatGrunt = Id(GCategory, 3);
    private static readonly Guid CatMucha = Id(GCategory, 4);
    private static readonly Guid CatRyby = Id(GCategory, 5);
    private static readonly Guid CatSprzet = Id(GCategory, 6);

    private static readonly Guid TagSzczupak = Id(GTag, 1);
    private static readonly Guid TagSandacz = Id(GTag, 2);
    private static readonly Guid TagKarp = Id(GTag, 3);
    private static readonly Guid TagOkon = Id(GTag, 4);
    private static readonly Guid TagKlen = Id(GTag, 5);
    private static readonly Guid TagPstrag = Id(GTag, 6);
    private static readonly Guid TagWobler = Id(GTag, 7);
    private static readonly Guid TagSpinning = Id(GTag, 8);
    private static readonly Guid TagZaneta = Id(GTag, 9);
    private static readonly Guid TagMucha = Id(GTag, 10);
    private static readonly Guid TagPoczatkujacy = Id(GTag, 11);
    private static readonly Guid TagSprzet = Id(GTag, 12);
    private static readonly Guid TagLowisko = Id(GTag, 13);

    private static readonly Guid Mute24h = Id(GSanctionType, 1);
    private static readonly Guid Mute7d = Id(GSanctionType, 2);
    private static readonly Guid Ban7d = Id(GSanctionType, 3);
    private static readonly Guid Ban30d = Id(GSanctionType, 4);
    private static readonly Guid BanPerm = Id(GSanctionType, 5);

    private static readonly Guid PostRegulamin = Id(GPost, 1);
    private static readonly Guid PostWoblery = Id(GPost, 2);
    private static readonly Guid PostSandacze = Id(GPost, 3);
    private static readonly Guid PostZaneta = Id(GPost, 4);
    private static readonly Guid PostJakaRyba = Id(GPost, 5);
    private static readonly Guid PostMuchowa = Id(GPost, 6);
    private static readonly Guid PostKolowrotek = Id(GPost, 7);
    private static readonly Guid PostSpam = Id(GPost, 8);
    private static readonly Guid PostOkon = Id(GPost, 9);
    private static readonly Guid PostPstrag = Id(GPost, 10);
    private static readonly Guid PostWspomnienia = Id(GPost, 11);
    private static readonly Guid PostSezon = Id(GPost, 12);

    // Dane, bez których forum nie działa. Uruchamiane w każdym środowisku, uzupełnia tylko puste tabele.
    public static async Task SeedReferenceDataAsync(ForumDbContext db)
    {
        if (!await db.SanctionTypes.AnyAsync())
            db.SanctionTypes.AddRange(BuildSanctionTypes());
        if (!await db.Categories.AnyAsync())
            db.Categories.AddRange(BuildCategories());

        await db.SaveChangesAsync();
    }

    // Dane przykładowe: konta, posty, komentarze itd. Tylko do bazy bez użytkowników.
    public static async Task SeedAsync(ForumDbContext db)
    {
        if (await db.Users.AnyAsync())
            return;

        await SeedReferenceDataAsync(db);

        var now = DateTime.UtcNow;

        db.Users.AddRange(BuildUsers(now));
        db.Tags.AddRange(BuildTags());
        db.UserSanctions.AddRange(BuildSanctions(now));
        db.Posts.AddRange(BuildPosts(now));
        db.PostTags.AddRange(BuildPostTags());
        db.Comments.AddRange(BuildComments(now));
        db.PostRatings.AddRange(BuildPostRatings(now));
        db.CommentRatings.AddRange(BuildCommentRatings(now));
        db.TwoFactorCodes.AddRange(BuildTwoFactorCodes(now));
        db.UserSessions.AddRange(BuildSessions(now));
        db.SecurityEvents.AddRange(BuildSecurityEvents(now));

        await db.SaveChangesAsync();
    }

    private static List<User> BuildUsers(DateTime now)
    {
        User U(Guid id, string name, Guid role, string hash, int daysAgo,
            string? bio = null, string? avatar = null, DateTime? deletedAt = null) => new()
        {
            Id = id,
            Username = name,
            Email = $"{name.Replace('_', '.')}@forum.test",
            PasswordHash = hash,
            RoleId = role,
            Bio = bio,
            AvatarFilename = avatar,
            CreatedAt = now.AddDays(-daysAgo),
            DeletedAt = deletedAt
        };

        return
        [
            U(Admin, "admin", Role.AdminId, AdminHash, 120,
                "Administrator forum. Wędkuję od 25 lat, głównie na rzekach."),
            U(Moderator, "moderator", Role.ModeratorId, ModeratorHash, 110,
                "Pilnuję porządku. Zgłoszenia piszcie prywatnie lub w wątku regulaminu."),
            U(Marek, "szczupakmarek", Role.UserId, UserHash, 80,
                "Szczupaki, sandacze i dużo cierpliwości. Łowię głównie z brzegu.",
                "3f2a9c1e-5d7b-4a68-9e21-0b6c7d8e9f10.jpg"),
            U(Ania, "karpiowa_ania", Role.UserId, UserHash, 70,
                "Karpiarka z zamiłowania, weekendy spędzam nad stawem.",
                "a1b2c3d4-e5f6-4789-8abc-def012345678.png"),
            U(Spinner, "spinningowiec", Role.UserId, UserHash, 65,
                "Lekki spinning, rzeki i zalewy. Zawsze z podbierakiem."),
            U(Tomek, "muchowy_tomek", Role.UserId, UserHash, 60,
                "Muszkarz z Beskidów. Pstrąg potokowy to moja pasja.",
                "0c9d8e7f-6a5b-4c3d-8e2f-1a0b9c8d7e6f.jpg"),
            U(Nowy, "nowy_wedkarz", Role.UserId, UserHash, 3),
            U(Spamer, "spamer99", Role.UserId, UserHash, 15),
            U(Basia, "cicha_basia", Role.UserId, UserHash, 40,
                "Łowię rzadko, za to z przyjemnością."),
            U(Bury, "stary_bury", Role.UserId, UserHash, 90,
                "Na wodzie od czasów, gdy kołowrotki były z żeliwa."),
            U(Usuniety, "usuniety_user", Role.UserId, UserHash, 100,
                deletedAt: now.AddDays(-21))
        ];
    }

    private static List<SanctionType> BuildSanctionTypes() =>
    [
        new() { Id = Mute24h, Name = "Wyciszenie 24h", Kind = SanctionKind.Mute, DefaultDurationMinutes = 1440 },
        new() { Id = Mute7d, Name = "Wyciszenie 7 dni", Kind = SanctionKind.Mute, DefaultDurationMinutes = 10080 },
        new() { Id = Ban7d, Name = "Ban 7 dni", Kind = SanctionKind.Ban, DefaultDurationMinutes = 10080 },
        new() { Id = Ban30d, Name = "Ban 30 dni", Kind = SanctionKind.Ban, DefaultDurationMinutes = 43200 },
        new() { Id = BanPerm, Name = "Ban permanentny", Kind = SanctionKind.Ban, DefaultDurationMinutes = null }
    ];

    private static List<UserSanction> BuildSanctions(DateTime now) =>
    [
        new()
        {
            Id = Id(GSanction, 1), UserId = Spamer, IssuedById = Moderator, SanctionTypeId = Mute24h,
            Reason = "Reklama sklepu internetowego w wątku o woblerach",
            StartsAt = now.AddDays(-12), ExpiresAt = now.AddDays(-12).AddMinutes(1440)
        },
        new()
        {
            Id = Id(GSanction, 2), UserId = Spamer, IssuedById = Admin, SanctionTypeId = BanPerm,
            Reason = "Wielokrotny spam reklamowy mimo ostrzeżenia",
            StartsAt = now.AddDays(-10), ExpiresAt = null
        },
        new()
        {
            Id = Id(GSanction, 3), UserId = Basia, IssuedById = Moderator, SanctionTypeId = Mute7d,
            Reason = "Kłótnia i wyzwiska w komentarzach",
            StartsAt = now.AddDays(-2), ExpiresAt = now.AddDays(-2).AddMinutes(10080)
        },
        new()
        {
            Id = Id(GSanction, 4), UserId = Bury, IssuedById = Moderator, SanctionTypeId = Mute24h,
            Reason = "Off-topic w dziale o rozpoznawaniu ryb",
            StartsAt = now.AddDays(-20), ExpiresAt = now.AddDays(-20).AddMinutes(1440)
        },
        new()
        {
            Id = Id(GSanction, 5), UserId = Marek, IssuedById = Admin, SanctionTypeId = Ban7d,
            Reason = "Podejrzenie podwójnego konta",
            StartsAt = now.AddDays(-40), ExpiresAt = now.AddDays(-40).AddMinutes(10080),
            RevokedAt = now.AddDays(-39)
        }
    ];

    private static List<Category> BuildCategories() =>
    [
        new() { Id = CatOgloszenia, Name = "Ogłoszenia i regulamin", Description = "Informacje od administracji i zasady forum.", SortOrder = 1 },
        new() { Id = CatSpinning, Name = "Spinning", Description = "Łowienie na przynęty sztuczne: woblery, gumy, błystki.", SortOrder = 2 },
        new() { Id = CatGrunt, Name = "Metoda gruntowa i spławik", Description = "Zanęty, przynęty naturalne, karpiarstwo.", SortOrder = 3 },
        new() { Id = CatMucha, Name = "Mucharstwo", Description = "Wędkarstwo muchowe, wiązanie much, łowiska.", SortOrder = 4 },
        new() { Id = CatRyby, Name = "Rozpoznawanie ryb", Description = "Nie wiesz, co złowiłeś? Pokaż zdjęcie.", SortOrder = 5 },
        new() { Id = CatSprzet, Name = "Sprzęt i porady", Description = "Wędki, kołowrotki, akcesoria i opinie o nich.", SortOrder = 6 }
    ];

    private static List<Tag> BuildTags() =>
    [
        new() { Id = TagSzczupak, Name = "szczupak" },
        new() { Id = TagSandacz, Name = "sandacz" },
        new() { Id = TagKarp, Name = "karp" },
        new() { Id = TagOkon, Name = "okoń" },
        new() { Id = TagKlen, Name = "kleń" },
        new() { Id = TagPstrag, Name = "pstrąg" },
        new() { Id = TagWobler, Name = "wobler" },
        new() { Id = TagSpinning, Name = "spinning" },
        new() { Id = TagZaneta, Name = "zanęta" },
        new() { Id = TagMucha, Name = "mucha" },
        new() { Id = TagPoczatkujacy, Name = "początkujący" },
        new() { Id = TagSprzet, Name = "sprzęt" },
        new() { Id = TagLowisko, Name = "łowisko" }
    ];

    private static List<Post> BuildPosts(DateTime now) =>
    [
        new()
        {
            Id = PostRegulamin, CategoryId = CatOgloszenia, AuthorId = Admin,
            Title = "Regulamin forum – przeczytaj przed pierwszym postem",
            Content = "Witajcie na forum wędkarskim! Kilka zasad: szanujemy się nawzajem, nie wklejamy reklam ani spamu, " +
                      "przestrzegamy przepisów i okresów ochronnych, a ryby chronione wypuszczamy. " +
                      "Złamanie regulaminu może skutkować wyciszeniem lub banem.",
            IsPinned = true, IsLocked = true, CreatedAt = now.AddDays(-110)
        },
        new()
        {
            Id = PostWoblery, CategoryId = CatSpinning, AuthorId = Spinner,
            Title = "Jakie woblery na szczupaka jesienią?",
            Content = "Wchodzi chłodny sezon i szukam sprawdzonych woblerów na szczupaka. Łowię głównie na zalewie, " +
                      "głębokość do 4 metrów. Czego używacie i w jakich kolorach?",
            CreatedAt = now.AddDays(-30)
        },
        new()
        {
            Id = PostSandacze, CategoryId = CatSpinning, AuthorId = Marek,
            Title = "Pierwsza wyprawa na sandacze – co zabrać?",
            Content = "W weekend planuję pierwszy wieczór nad rzeką pod kątem sandaczy. Co poza przynętami warto mieć w plecaku?",
            CreatedAt = now.AddDays(-25)
        },
        new()
        {
            Id = PostZaneta, CategoryId = CatGrunt, AuthorId = Ania,
            Title = "Zanęta na karpia – własna mieszanka",
            Content = "Mieszam zanętę z kukurydzy, pelletu i odrobiny mielonych konopi. Ktoś ma lepszy przepis albo uwagi do proporcji?",
            CreatedAt = now.AddDays(-22)
        },
        new()
        {
            Id = PostJakaRyba, CategoryId = CatRyby, AuthorId = Nowy,
            Title = "Jaka to ryba? Złowiona w małej rzece",
            Content = "Złowiłem dziś srebrzystą rybę z dużymi łuskami i ciemniejszymi płetwami, około 40 cm. Pomożecie rozpoznać?",
            CreatedAt = now.AddDays(-2)
        },
        new()
        {
            Id = PostMuchowa, CategoryId = CatMucha, AuthorId = Tomek,
            Title = "Wędka muchowa dla początkującego – klasa 5 czy 6?",
            Content = "Kupuję pierwszy zestaw muchowy do łowienia pstrągów w potokach i średnich rzekach. Którą klasę wybrać?",
            CreatedAt = now.AddDays(-20)
        },
        new()
        {
            Id = PostKolowrotek, CategoryId = CatSprzet, AuthorId = Marek,
            Title = "Kołowrotek do 300 zł – polecacie?",
            Content = "Szukam kołowrotka do lekkiego spinningu, budżet do 300 zł. Na co zwrócić uwagę poza ceną?",
            CreatedAt = now.AddDays(-18)
        },
        new()
        {
            Id = PostSpam, CategoryId = CatSprzet, AuthorId = Spamer,
            Title = "KUP TERAZ WĘDKI TANIO!!!",
            Content = "Najtańsze wędki i kołowrotki, wejdź na mój profil po kod rabatowy!!!",
            CreatedAt = now.AddDays(-11),
            DeletedAt = now.AddDays(-11).AddHours(2), DeletedById = Moderator
        },
        new()
        {
            Id = PostOkon, CategoryId = CatGrunt, AuthorId = Bury,
            Title = "Okoń w jeziorze – gdzie szukać zimą?",
            Content = "Chcę wybrać się pod lód na okonie. Gdzie najlepiej szukać stad i jakiej przynęty używać?",
            CreatedAt = now.AddDays(-9)
        },
        new()
        {
            Id = PostPstrag, CategoryId = CatMucha, AuthorId = Tomek,
            Title = "Najlepsze łowisko pstrąga w Beskidach",
            Content = "Dzielę się swoją ulubioną miejscówką na pstrąga potokowego: górny odcinek potoku, szybki nurt i dużo kryjówek. " +
                      "Uwaga: łowisko ma własny regulamin, sprawdźcie go przed wyjazdem.",
            CreatedAt = now.AddDays(-14), UpdatedAt = now.AddDays(-13)
        },
        new()
        {
            Id = PostWspomnienia, CategoryId = CatGrunt, AuthorId = Usuniety,
            Title = "Moje wspomnienia znad Mazur",
            Content = "Kilka historii z wypraw nad mazurskie jeziora, od pierwszego szczupaka po noce spędzone w namiocie.",
            CreatedAt = now.AddDays(-60)
        },
        new()
        {
            Id = PostSezon, CategoryId = CatOgloszenia, AuthorId = Moderator,
            Title = "Okres ochronny szczupaka – przypomnienie",
            Content = "Przypominam o sprawdzeniu aktualnego wykazu okresów ochronnych i wymiarów ochronnych przed wyjazdem nad wodę.",
            IsPinned = true, CreatedAt = now.AddDays(-5)
        }
    ];

    private static List<PostTag> BuildPostTags() =>
    [
        new() { PostId = PostWoblery, TagId = TagSzczupak },
        new() { PostId = PostWoblery, TagId = TagWobler },
        new() { PostId = PostWoblery, TagId = TagSpinning },
        new() { PostId = PostSandacze, TagId = TagSandacz },
        new() { PostId = PostSandacze, TagId = TagPoczatkujacy },
        new() { PostId = PostSandacze, TagId = TagSpinning },
        new() { PostId = PostZaneta, TagId = TagKarp },
        new() { PostId = PostZaneta, TagId = TagZaneta },
        new() { PostId = PostJakaRyba, TagId = TagLowisko },
        new() { PostId = PostMuchowa, TagId = TagMucha },
        new() { PostId = PostMuchowa, TagId = TagPstrag },
        new() { PostId = PostMuchowa, TagId = TagPoczatkujacy },
        new() { PostId = PostMuchowa, TagId = TagSprzet },
        new() { PostId = PostKolowrotek, TagId = TagSprzet },
        new() { PostId = PostKolowrotek, TagId = TagSpinning },
        new() { PostId = PostSpam, TagId = TagSprzet },
        new() { PostId = PostOkon, TagId = TagOkon },
        new() { PostId = PostOkon, TagId = TagLowisko },
        new() { PostId = PostPstrag, TagId = TagPstrag },
        new() { PostId = PostPstrag, TagId = TagMucha },
        new() { PostId = PostPstrag, TagId = TagLowisko },
        new() { PostId = PostSezon, TagId = TagSzczupak }
    ];

    private static List<Comment> BuildComments(DateTime now)
    {
        var list = new List<Comment>();

        void C(int n, Guid post, Guid author, string content, DateTime created,
            DateTime? updated = null, DateTime? deleted = null, Guid? deletedBy = null) =>
            list.Add(new Comment
            {
                Id = Id(GComment, n), PostId = post, AuthorId = author, Content = content,
                CreatedAt = created, UpdatedAt = updated, DeletedAt = deleted, DeletedById = deletedBy
            });

        C(1, PostRegulamin, Marek, "Dzięki za jasne zasady, dobrze że jest przypięte.", now.AddDays(-109));
        C(2, PostRegulamin, Ania, "Czy zdjęcia ryb z poprzednich sezonów też można dodawać?", now.AddDays(-108));
        C(3, PostRegulamin, Admin, "Tak, jeśli są Twoje własne.", now.AddDays(-108).AddHours(3));

        C(4, PostWoblery, Marek, "Jesienią najlepiej pracują u mnie woblery suspendujące, 11–13 cm, w naturalnych barwach.", now.AddDays(-29));
        C(5, PostWoblery, Tomek, "Polecam też gumy na główce 14–20 g, szczególnie na głębszych miejscówkach.", now.AddDays(-29).AddHours(2));
        C(6, PostWoblery, Spinner, "Dzięki, wypróbuję w weekend nad zalewem.", now.AddDays(-28));
        C(7, PostWoblery, Spamer, "Tanie woblery, zapraszam na mój profil!!!", now.AddDays(-12),
            deleted: now.AddDays(-12).AddHours(1), deletedBy: Moderator);
        C(27, PostWoblery, Usuniety, "Ja zawsze brałem białe gumy, szczupaki łapały jak szalone.", now.AddDays(-27));

        C(8, PostSandacze, Spinner, "Zabierz latarkę czołową, podbierak i dłuższy przypon fluorocarbonowy. Sandacz bierze najlepiej o zmroku.", now.AddDays(-24));
        C(9, PostSandacze, Basia, "Ubierz się warstwowo, wieczorem nad wodą robi się zimno.", now.AddDays(-24).AddHours(4));
        C(10, PostSandacze, Marek, "Dzięki wszystkim! Zrelacjonuję wyprawę po weekendzie.", now.AddDays(-23),
            updated: now.AddDays(-23).AddMinutes(20));

        C(11, PostZaneta, Bury, "Dodaję mielone konopie i trochę kukurydzy. Karp bierze chętnie nawet w chłodniejszej wodzie.", now.AddDays(-21));
        C(12, PostZaneta, Marek, "Uważaj z ilością, przekarmione łowisko może przestać brać.", now.AddDays(-21).AddHours(5));
        C(13, PostZaneta, Ania, "Dobra uwaga, następnym razem zmniejszę porcję.", now.AddDays(-20));

        C(14, PostJakaRyba, Marek, "Wygląda na klenia. Zwróć uwagę na duże łuski i ciemne obrzeża płetwy ogonowej.", now.AddDays(-2).AddHours(1));
        C(15, PostJakaRyba, Ania, "Zgadzam się, to kleń. Gratulacje!", now.AddDays(-2).AddHours(2));
        C(16, PostJakaRyba, Nowy, "Dziękuję, wypuściłem go z powrotem.", now.AddDays(-1));

        C(17, PostMuchowa, Bury, "Do pstrąga w małych rzekach wystarczy klasa 4 lub 5, szóstka to raczej na większe wody.", now.AddDays(-19));
        C(18, PostMuchowa, Spinner, "Klasa 5 to najbardziej uniwersalny wybór na początek.", now.AddDays(-19).AddHours(6));

        C(19, PostKolowrotek, Spinner, "Rozmiar 2500 do lekkiego spinningu jest w sam raz, zwróć uwagę na płynność hamulca.", now.AddDays(-17));
        C(20, PostKolowrotek, Tomek, "Sprawdź używane kołowrotki z dobrych marek, często jest lepsza jakość za tę samą cenę.", now.AddDays(-17).AddHours(3));

        C(21, PostSpam, Marek, "To spam, zgłaszam do moderacji.", now.AddDays(-11).AddHours(1));

        C(22, PostOkon, Ania, "Zimą okonie trzymają się głębszych dołów, najlepiej przy wejściu do zatoki.", now.AddDays(-8));
        C(23, PostOkon, Bury, "Dzięki, sprawdzę przy najbliższym lodzie.", now.AddDays(-8).AddHours(5));

        C(24, PostPstrag, Bury, "Dopisz proszę, czy obowiązuje tam zakaz zabierania ryb. Ostatnio zmieniały się przepisy.", now.AddDays(-13).AddHours(3));
        C(25, PostPstrag, Tomek, "Dodałem informację w poście, ale sprawdźcie aktualny regulamin łowiska.", now.AddDays(-13).AddHours(5));

        C(26, PostWspomnienia, Bury, "Fajne wspomnienia, szkoda że autora już tu nie ma.", now.AddDays(-20));

        C(28, PostSezon, Marek, "Dzięki za przypomnienie, zawsze sprawdzam aktualny wykaz.", now.AddDays(-4));
        C(29, PostSezon, Ania, "Napisałam coś nie na temat, usuwam.", now.AddDays(-4).AddHours(2),
            deleted: now.AddDays(-4).AddHours(3), deletedBy: Ania);

        return list;
    }

    private static List<PostRating> BuildPostRatings(DateTime now)
    {
        var list = new List<PostRating>();
        var minute = 0;

        void R(Guid post, Guid user, short value) =>
            list.Add(new PostRating { PostId = post, UserId = user, Value = value, CreatedAt = now.AddDays(-1).AddMinutes(minute++) });

        R(PostRegulamin, Marek, 1); R(PostRegulamin, Ania, 1); R(PostRegulamin, Spinner, 1);
        R(PostRegulamin, Tomek, 1); R(PostRegulamin, Bury, 1);

        R(PostWoblery, Marek, 1); R(PostWoblery, Tomek, 1); R(PostWoblery, Ania, 1);
        R(PostWoblery, Bury, 1); R(PostWoblery, Nowy, 1); R(PostWoblery, Spamer, -1);

        R(PostSandacze, Spinner, 1); R(PostSandacze, Ania, 1); R(PostSandacze, Tomek, 1);

        R(PostZaneta, Marek, 1); R(PostZaneta, Bury, 1); R(PostZaneta, Tomek, -1);

        R(PostJakaRyba, Marek, 1); R(PostJakaRyba, Ania, 1);

        R(PostMuchowa, Bury, 1); R(PostMuchowa, Spinner, 1); R(PostMuchowa, Ania, 1); R(PostMuchowa, Marek, 1);

        R(PostKolowrotek, Spinner, 1); R(PostKolowrotek, Tomek, -1); R(PostKolowrotek, Ania, -1);

        R(PostSpam, Marek, -1); R(PostSpam, Ania, -1); R(PostSpam, Tomek, -1); R(PostSpam, Spinner, -1);

        R(PostOkon, Ania, 1); R(PostOkon, Marek, 1);

        R(PostPstrag, Bury, 1); R(PostPstrag, Marek, 1); R(PostPstrag, Ania, 1);
        R(PostPstrag, Spinner, 1); R(PostPstrag, Nowy, 1);

        R(PostWspomnienia, Bury, 1);

        R(PostSezon, Marek, 1); R(PostSezon, Ania, 1); R(PostSezon, Spinner, 1);

        return list;
    }

    private static List<CommentRating> BuildCommentRatings(DateTime now)
    {
        var list = new List<CommentRating>();
        var minute = 0;

        void R(int comment, Guid user, short value) =>
            list.Add(new CommentRating
            {
                CommentId = Id(GComment, comment), UserId = user, Value = value,
                CreatedAt = now.AddHours(-12).AddMinutes(minute++)
            });

        R(4, Spinner, 1); R(4, Tomek, 1); R(4, Ania, 1);
        R(5, Spinner, 1); R(5, Marek, 1);
        R(7, Marek, -1);
        R(8, Marek, 1); R(8, Ania, 1); R(8, Tomek, 1);
        R(11, Ania, 1); R(11, Marek, 1);
        R(12, Ania, 1); R(12, Bury, 1);
        R(14, Nowy, 1); R(14, Ania, 1); R(14, Spinner, 1);
        R(17, Tomek, 1); R(17, Spinner, 1);
        R(19, Marek, 1);
        R(20, Marek, -1);
        R(22, Bury, 1); R(22, Marek, 1);
        R(24, Tomek, 1);
        R(25, Bury, 1); R(25, Marek, 1); R(25, Ania, 1);

        return list;
    }

    private static List<TwoFactorCode> BuildTwoFactorCodes(DateTime now) =>
    [
        new()
        {
            Id = Id(GCode, 1), UserId = Marek, CodeHash = Code123456Hash,
            CreatedAt = now.AddMinutes(-1), ExpiresAt = now.AddMinutes(9), FailedAttempts = 0
        },
        new()
        {
            Id = Id(GCode, 2), UserId = Ania, CodeHash = Code654321Hash,
            CreatedAt = now.AddHours(-1), ExpiresAt = now.AddMinutes(-50), FailedAttempts = 0
        },
        new()
        {
            Id = Id(GCode, 3), UserId = Spinner, CodeHash = Code654321Hash,
            CreatedAt = now.AddHours(-3), ExpiresAt = now.AddHours(-3).AddMinutes(10), FailedAttempts = 1,
            UsedAt = now.AddHours(-3).AddMinutes(2)
        },
        new()
        {
            Id = Id(GCode, 4), UserId = Tomek, CodeHash = Code654321Hash,
            CreatedAt = now.AddMinutes(-3), ExpiresAt = now.AddMinutes(7), FailedAttempts = 5
        }
    ];

    private static List<UserSession> BuildSessions(DateTime now)
    {
        UserSession S(int n, Guid user, DateTime issued, DateTime expires, DateTime? revoked = null) => new()
        {
            Id = Id(GSession, n),
            Jti = Id(GSession, n).ToString("N"),
            UserId = user,
            RefreshTokenHash = RefreshTokenHash,
            IssuedAt = issued,
            ExpiresAt = expires,
            RevokedAt = revoked
        };

        return
        [
            S(1, Admin, now.AddHours(-2), now.AddDays(7)),
            S(2, Marek, now.AddDays(-1), now.AddDays(6)),
            S(3, Ania, now.AddDays(-2), now.AddDays(5), revoked: now.AddDays(-2).AddHours(1)),
            S(4, Spamer, now.AddDays(-10).AddHours(-3), now.AddDays(-3), revoked: now.AddDays(-10)),
            S(5, Spinner, now.AddDays(-20), now.AddDays(-13))
        ];
    }

    private static List<SecurityEvent> BuildSecurityEvents(DateTime now)
    {
        var list = new List<SecurityEvent>();
        var n = 0;

        void E(Guid? user, string? identifier, string type, string ip, DateTime at) =>
            list.Add(new SecurityEvent
            {
                Id = Id(GEvent, ++n), UserId = user, Identifier = identifier,
                EventType = type, IpAddress = ip, CreatedAt = at
            });

        E(Admin, "admin@forum.test", SecurityEventTypes.LoginOk, "203.0.113.10", now.AddHours(-2));
        E(Admin, "admin@forum.test", SecurityEventTypes.TwoFactorCodeSent, "203.0.113.10", now.AddHours(-2).AddSeconds(1));
        E(Admin, "admin@forum.test", SecurityEventTypes.TwoFactorOk, "203.0.113.10", now.AddHours(-2).AddMinutes(1));

        E(Marek, "szczupakmarek", SecurityEventTypes.LoginFailed, "198.51.100.23", now.AddMinutes(-6));
        E(Marek, "szczupakmarek", SecurityEventTypes.LoginFailed, "198.51.100.23", now.AddMinutes(-5));
        E(Marek, "szczupakmarek", SecurityEventTypes.LoginOk, "198.51.100.23", now.AddMinutes(-1));
        E(Marek, "szczupakmarek", SecurityEventTypes.TwoFactorCodeSent, "198.51.100.23", now.AddMinutes(-1));

        E(Tomek, "muchowy_tomek", SecurityEventTypes.LoginOk, "198.51.100.77", now.AddMinutes(-4));
        E(Tomek, "muchowy_tomek", SecurityEventTypes.TwoFactorCodeSent, "198.51.100.77", now.AddMinutes(-3));
        for (var i = 0; i < 5; i++)
            E(Tomek, "muchowy_tomek", SecurityEventTypes.TwoFactorFailed, "198.51.100.77", now.AddMinutes(-2).AddSeconds(i * 10));

        for (var i = 0; i < 8; i++)
            E(Admin, "admin@forum.test", SecurityEventTypes.LoginFailed, "192.0.2.66", now.AddMinutes(-30).AddSeconds(i * 15));
        for (var i = 0; i < 3; i++)
            E(null, "root", SecurityEventTypes.LoginFailed, "192.0.2.66", now.AddMinutes(-28).AddSeconds(i * 15));

        E(Ania, "karpiowa_ania", SecurityEventTypes.LoginOk, "2001:db8::a1", now.AddDays(-2));
        E(Ania, "karpiowa_ania", SecurityEventTypes.TwoFactorOk, "2001:db8::a1", now.AddDays(-2).AddMinutes(1));
        E(Ania, "karpiowa_ania", SecurityEventTypes.PasswordChanged, "2001:db8::a1", now.AddDays(-2).AddMinutes(30));
        E(Ania, "karpiowa_ania", SecurityEventTypes.Logout, "2001:db8::a1", now.AddDays(-2).AddHours(1));

        E(Spinner, "spinningowiec", SecurityEventTypes.TokenRefreshed, "198.51.100.5", now.AddDays(-14));
        E(Spinner, "spinningowiec", SecurityEventTypes.TokenReuseDetected, "192.0.2.99", now.AddDays(-14).AddMinutes(5));

        E(Spamer, "spamer99", SecurityEventTypes.LoginFailed, "203.0.113.200", now.AddDays(-9));

        return list;
    }
}
