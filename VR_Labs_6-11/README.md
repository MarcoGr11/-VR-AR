# VR Tour: збройова кімната та тир

Фінальний проєкт з AR/VR (ЧНУ). Автор: Бабин Богдан.

Віртуальний тур для Meta Quest 2/3/3S. Два приміщення: збройова кімната і тир, між ними двері та вогневе вікно над стійкою. Користувач стартує перед головним меню, після «Почати» ходить або телепортується. Предмети зі столу можна брати й кидати, автомат вставляється в стійку-сокет, мішені й кнопка прожектора реагують на промінь. В обох приміщеннях є інформаційні панелі, фоновий звук і точкові 3D-джерела.

Сцена фінального проєкту: `Assets/Scenes/GunRange.unity`. Інші сцени в проєкті — окрема сцена лаби 6 з OVRCameraRig (`Lab6_MetaRig`) і проміжні копії, у збірку вони не входять. AR-лаби 1–5 лежать у сусідній папці `AR_Labs_1-5`.

## Керування (контролери Quest)

| Дія | Кнопка |
|---|---|
| Плавний рух | Лівий стік |
| Телепорт | Правий стік уперед, навести дугу, відпустити |
| Поворот на 45° / розворот | Правий стік ліворуч-праворуч / назад |
| Взяти предмет | Хват (Grip) |
| Кинути | Рух рукою і відпустити хват |
| Активувати мішень, натиснути кнопку UI | Курок (Trigger) |

## Що де в сцені

| Блок | Об'єкти |
|---|---|
| Риг | `XR Origin (VR Rig)`, Floor tracking, Character Controller |
| Приміщення | `GunRange_Room`, перегородка з дверима `GunRange_Room/Partition` |
| Взаємодія | `Lab7_DirectGrab` (8 предметів), `Lab7_RayTargets` (3 мішені-префаби і кнопка прожектора), `Lab7_Socket` |
| Переміщення | `Lab8_Teleport` (7 Area, 2 Anchor), `XR Origin/Locomotion` |
| Світло | `Lab9_Lighting`, запечені lightmaps у `Assets/Scenes/GunRange` |
| Звук | `Lab10_Audio`, точкові джерела на `Grab_Radio` і `Vent_ExhaustFan` |
| Інтерфейс | `Lab11_UI`: головне меню, інфостанції в кожному приміщенні (префаб `Assets/UI/InfoStation.prefab`) |

## Скрипти

| Скрипт | Призначення |
|---|---|
| `VRMenu` | Блокує рух до «Почати», «Вихід» закриває застосунок |
| `InfoPanel` | Відкриває і закриває інформаційну панель, звук кліку |
| `RayActivatable` | Підсвічування мішені при наведенні, перемикання кольору і світла |
| `InteractionSound` | Звук захоплення предмета і активації мішені |
| `BodyIgnoresGrabbables` | Предмет у руці не штовхає тіло гравця |
| `HeadCollision` | Не пускає камеру в стіни: якщо нахилитися в стіну або зсунути шолом, риг відштовхується назад |
| `SnapTurnAngleSetting` | Вибір кута повороту 30/45/90° в Inspector |
| `Editor/GunRangeBuilder` | Будує сцену крок за кроком (меню GunRange) і збирає APK |

## Версії

- Unity 6000.6.0f1 (Unity 6.6), URP 17.6
- XR Interaction Toolkit 3.6.0, OpenXR 1.18.0, Meta XR Core SDK 207.0.1, Unity OpenXR Meta 2.6.1
- Збірка: Android, IL2CPP, ARM64, Vulkan, ASTC, Package Name `com.chnu.vrtour.babyn`

## Збірка

Меню `GunRange` → `Quest - Build Test APK`, або `File` → `Build Profiles` → Android → Build. Встановлення на шолом: `adb install -r VRTour_Babyn.apk` або Meta Quest Developer Hub.

## Джерела

- **3D-моделі:** файли `.glb` у `Assets/Models`, завантажені з Sketchfab. TODO: вписати посилання й ліцензію кожної моделі.
- **Звуки:** `Ambient_RoomTone`, `Radio_Chatter`, `Fan_ExhaustLoop`, `Grab_Thump`, `Target_Ping` синтезовані власноруч (Python). Клік кнопок `Button_22_click` взято з шаблону Unity VR Template.
- **Текстури:** з моделей Sketchfab і власні матеріали URP Lit у `Assets/Materials`.
