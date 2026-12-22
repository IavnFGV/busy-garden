# Движок движения

Программа берёт свой цветок через Flower.Get(id). RaySignShape.Of(flower, 48) даёт 49 лучей со стеблем, RaySignShape.Icon(flower, size, 48) — столько же лучей своего малого значка. RaySignShape.Name(flower, word, 48) – название из тех же лучей; герой назначается в Letters.Word.

- RayStroke содержит геометрию DataRay, прозрачность и долю цвета. SignMorph.Frame возвращает кадр между фигурами с равным числом лучей. RaySignMotion хранит свой цветок. SetFlower, SetIcon и SetMenu выбирают его фигуры; Set принимает лучи своего названия. Текущий кадр запоминается при смене цели.
- RayPairs.Order решает, какой луч каким станет: герой остаётся героем, остальные идут кратчайшим путём. Так складываются цветки из линий и все названия. Кольцо ромашки обходится по порядку, как в Стенографе.
- Icons.Get("settings") находит значок по имени, Icons.Register добавляет значки программы. Их принимают MenuIconMorph, MenuHoverMotion и SetMenu; короткие имена MenuIcon подходят там же. MenuIconShape.Strokes даёт значок из 49 лучей. MenuIconMorph.Frame превращает его в переданный цветок. MenuHoverMotion.Hover принимает наведение и уход, Frame принимает время в секундах. Значок рамки окна (RayIcon.Blooms = false) на мышь не отзывается.
- FlightMotion.At возвращает рамки и долю видимости, RayUnroll.At — лучи, доли вдоль линии и стебель. FlightPreparation проверяет срок подготовки.
- HeaderBloom.Circle ведёт героя по кругу, HeaderBloom.Wind качает лучи. HeaderBloomMotion принимает наведение и возвращает кадры шапки. Breeze рассчитывает ветер от указателя.
- HeroMotion принимает определение героя, исходное состояние и переключатель. Dispatch выбирает переход по причине и событию. TextHeroMotion.Fix принимает координаты дома и концов исправленного слова. Frame даёт положение серединки, долю слова и вид курсора.
- RayMotion управляет движением с учётом настройки, системы и нагрузки. RayTicker позволяет запрашивать кадры лишь при движении.

Для рисования доступны типы RayStroke, RayIcon, MenuIcon, FlightBox, FlightFrame, RayTurn, UnrollPlace, UnrollFrame, HeroPoint, HeroFrame, TextHeroFrame, MotionTransition, MotionHeroDefinition, RayRole, RayLoad и перечисленные выше классы.

У ромашки в исходной сцене шапки лепестки разлетаются и отрастают, бутон раскрывается. Это свойства её рисунка. Общий движок использует круг героя и ветер.
