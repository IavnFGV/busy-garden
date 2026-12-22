# Движок движения

Программа берёт свой цветок через Flower.Get(id). RaySignShape.Of(flower, 48) даёт 49 лучей со стеблем, RaySignShape.Icon(flower, size, 48) — столько же лучей своего малого значка. RaySignShape.Name(flower, word, 48) – название из тех же лучей; герой назначается в Letters.Word.

- RayStroke содержит геометрию DataRay, прозрачность и долю цвета. SignMorph.Frame возвращает кадр между фигурами с равным числом лучей. RaySignMotion хранит свой цветок. SetFlower, SetIcon и SetMenu выбирают его фигуры; Set принимает лучи своего названия. Текущий кадр запоминается при смене цели.
- RayPairs.Order решает, какой луч каким станет: герой остаётся героем, остальные идут кратчайшим путём. Так складываются цветки из линий и все названия. Кольцо ромашки обходится по порядку, как в Стенографе.
- Icons.Get("settings") находит значок по имени, Icons.Register добавляет значки программы. Их принимают MenuIconMorph, MenuHoverMotion и SetMenu; короткие имена MenuIcon подходят там же. MenuIconShape.Strokes даёт значок из 49 лучей. MenuIconMorph.Frame превращает его в переданный цветок. MenuHoverMotion.Hover принимает наведение и уход, Frame принимает время в секундах. Значок рамки окна (RayIcon.Blooms = false) на мышь не отзывается.
- FlightMotion.At возвращает рамки и долю видимости, RayUnroll.At — лучи, доли вдоль линии и стебель. FlightPreparation проверяет срок подготовки.
- FlowerLife – как оживает один цветок: превращение из значка, жизнь в значке и в шапке. Программа наследует его для своего цветка, см. [onboarding.md](onboarding.md). HeaderBloomMotion и MenuHoverMotion решают, когда это показывать. Breeze рассчитывает ветер от указателя.
- HeroMotion принимает таблицу героя, исходное состояние и выключатель. Таблицу программа читает через MotionHeroDefinition.Parse. Dispatch выбирает переход по причине и событию.
- RayMotion управляет движением с учётом настройки, системы и нагрузки. RayTicker позволяет запрашивать кадры лишь при движении.

Для рисования доступны типы RayStroke, RayIcon, MenuIcon, FlightBox, FlightFrame, RayTurn, UnrollPlace, UnrollFrame, HeroFrame, MotionTransition, MotionHeroDefinition, RayRole, RayLoad и перечисленные выше классы.

Круг героя и ветер – движения ромашки (DaisyLife), другие цветки их не получают.
