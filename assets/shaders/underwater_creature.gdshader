shader_type canvas_item;
render_mode blend_mix;

// ============================================================================
// Dark Space — процедурная подводная «золотая рыбка» / морская тварь (SDF).
// Полноэкранный canvas_item: SDF-реймарчинг существа, пузырьков-сфер в сетке,
// каустический свет, вода-фон и туман. Текстур и сэмплеров нет вообще: всё
// считается аналитически из UV, resolution и времени.
//
// ИСТОЧНИК: референс владельца проекта «underwater creature» (Shadertoy-стиль,
// сводка формул — docs/ref-underwater-creature.glsl.txt). Оригинал использовал
// имя известного персонажа-рыбки; в порте все имена нейтральные (fish_* /
// «золотая рыбка / морская тварь»), а палитра — своя: золотисто-оранжевое
// тело, кремовое брюшко, белые плавники, коралловые губы, бирюзово-зелёная
// радужка, синяя вода.
//
// ЧТО СОХРАНЕНО ИЗ РЕФЕРЕНСА (формулы 1:1, если не указано иное):
//   - примитивы SDF: fish_sphere(p,r) = length(p)-r;
//     fish_cylinder(p,r,h) = max(length(p.xy)-r, abs(p.z)-h);
//     fish_tube(p,r,w,h) = max(abs(length(p.xy)-r)-w, abs(p.z)-h);
//   - fish_smooth_union(a,b,r): h=clamp(.5+.5*(b-a)/r,0,1); mix(b,a,h)-r*h*(1-h);
//     fish_smooth_bump(lo,hi,w,x): (1-smoothstep(hi-w,hi+w,x))*smoothstep(lo-w,lo+w,x);
//   - fish_rotate_2d(q,a): cs=sin(a+vec2(pi/2,0)); vec2(dot(q,vec2(cs.x,-cs.y)),
//     dot(q.yx,cs)) — стандартный поворот точки на угол a;
//   - fish_hash3(p) = fract(sin(p+vec3(37,39,41))*43758.54) — хэш ячеек пузырьков;
//   - «болтанка» пловца: c=cos(2t); a=-.5*smoothstep(-.2,1.1,-p.z)*c;
//     p.xz=Rotate2D(p.xz, .1c+a); p.xy=Rotate2D(p.xy, .5a) — хвост уходит волной,
//     голова (z > 0.2) почти неподвижна;
//   - SDF тела: p.x *= 1+1.5*(p.y+.2)^2; p.xy *= 1+0.5*smoothstep(0,.5,-p.z);
//     хвостовое основание: q=(p-(0,0.2,0.5*(p.y-0.2)-0.14))*(1.4,1.7,0.6),
//     сфера r=0.4-0.2*smoothstep(0,1.5,1.3-p.z); основное тело:
//     q=p*(1.2,1.2,1+0.5*smoothstep(0,.5,-p.y-p.z)), r=0.37+smoothstep(0,1.7,-p.z);
//     оба объединены SmoothUnion;
//   - рот: «max(db, -cyl)» — из тела вырезается цилиндрическое отверстие
//     (радиус дышит вместе с челюстью mouthShape=sin(6t)), поверх — губы-трубка
//     (fish_tube), длина/толщина губ слегка пульсируют; тем же цилиндром
//     подрезается внутренний край губ, когда пасть открыта;
//   - рог на лбу — конус (здесь: точный round-cone из двух сфер, чтобы край
//     был скруглён), хвост — веерная мембрана с синусной волной по X, боковые
//     плавники — листья-мембраны с взмахом (sin(5t ± сдвиг)) и уводом назад,
//     спинной плавник — мембрана-парус с наклоном и рябью, глаза — сферы;
//   - взгляд глаза: fish_rotate_to_direction_limited — поворот зрачка в сторону
//     камеры с ограничением угла (0.55 рад), мигание примерно раз в 2.4 с
//     (пик закрытия при t ≈ 1.0, 3.4, 5.8 … с);
//   - реймарч сфер: нормаль — 4 отсчёта (тетраэдр), eps = 0.0002 (в референсе
//     0.0001); мягкая тень — 8/12/16 шагов вместо 30; реймарч рыбки — 48/72/96
//     шагов вместо 120; порог попадания 0.0005 локальных единиц;
//   - сетка пузырьков 0.5 (bubbleGrid): ячейка → хэш → сфера; реймарч пузырьков
//     (в референсе 120 шагов, здесь 32/48/64), пузырёк рисуется по Френелю с
//     отражением фона (BackgroundColor(reflect(rd,n)));
//   - турбулентный каустический свет fish_turbulent_light(p,n,t): проекции
//     vec2(dot(p.yzx,n), dot(p.zxy,n)), 2*pi*fract(uv*0.9+seed)−256,
//     время t+11, 7 итераций (4/5/7 по quality), сумма 1/length(bp/sin(qq)),
//     финал clamp(pow(abs(1.25-abs(.167+40c)),8),0,1); поверх — усиление
//     FISH_CAUSTIC_GAIN=2.6, чтобы каустические прожилки читались на рыбке;
//   - «тень воды» fish_water_shadow(rd): синусные каустические полосы по
//     азимуту/высоте луча * smoothstep(.5,1,rd.y)*.04;
//   - фон fish_background(rd): bg_color*(.24+.44*(rd.y+1)^2)*(1+gd*.05),
//     где gd — синусные полосы от азимута и высоты (плюс полосы тени воды);
//   - материал по ближайшей части (id): тело/хвост/плавники/рог/губы/глаз;
//     градиент «оранжевый корень → белый кончик» у плавников и хвоста;
//     спекуляр pow 32; подмес отражения фона по Френелю; туман по дистанции;
//     финальный clamp;
//   - камера: авто-облёт по азимуту и высоте (синусоиды от t и seed),
//     ro = viewMatrix*(0,0,-dist), rd = viewMatrix*normalize(vec3(uv,3)),
//     dist = 2 + 0.5*sin(.35t) в референсе (здесь 2.9+0.3*sin(.35t) и амплитуда
//     азимута 1.75 рад — чтобы хвост, рог и пузырьки помещались в кадр 4:3 и
//     камера показывала и анфас, и профиль), lightDir = normalize(.5,2,1).
//
// ЧТО АДАПТИРОВАНО:
//   - iTime → time_override >= 0 ? time_override : TIME*speed (стоп-кадр для
//     скриншотов); iResolution → resolution (аспект); iMouse не используется —
//     камера облетает сама; seed сдвигает фазы камеры, пузырьков и каустики;
//   - координаты кадра берутся из UV канваса (0..1) и resolution: так кадр не
//     зависит от window/stretch (физический буфер может быть в 2 раза больше
//     логического, как в этом проекте: 640×480 → 1280×960);
//   - рыбка вписана в ограничивающую сферу (локальные координаты, масштаб
//     FISH_SCALE=0.6): лучи мимо сферы пропускают SDF-реймарч вообще, а шаг
//     внутри сферы берётся с запасом FISH_STEP_FACTOR=0.70, потому что
//     анизотропные масштабирования тела (до ×1.8) завышают SDF-расстояние;
//     запас подобран по рендерам: при 0.45 качества 1 (48 шагов) не хватало
//     на тонкие мембраны (дыры в спинном плавнике и хвосте), при 0.70 дыр нет
//     на всех пресетах;
//   - рыбка плавно покачивается в воде (позиция от двух синусов), хвост и
//     плавники анимированы внутри SDF;
//   - ID частей: 0 тело, 1 хвост-веер, 2 боковые плавники, 3 рог, 4 губы,
//     5 глаз, 6 спинной плавник (цвета по ближайшей части);
//   - полость рта определяется в материале тела и губ (тёмный оттенок) —
//     отдельного ID у вырезанной полости нет; «веко» при мигании — цвет кожи
//     поверх глаза; тонкие мембраны (плавники/хвост) подсвечиваются мягче
//     (просвечивание) и почти не отражают фон, иначе белые плавники темнели;
//   - пузырьки: вместо сдвига всей сетки по времени у каждой ячейки свой
//     период подъёма (phase от хэша) — пузырьки всплывают в пределах ячейки;
//     центры и радиусы подобраны так, что до границы ячейки всегда остаётся
//     запас FISH_BUBBLE_GAP=0.085 мира; шаг реймарча = min(d, GAP), поэтому
//     луч не перепрыгивает пузырьки в соседних ячейках (в ранней версии были
//     «срезанные» пузырьки); ~30% ячеек пустые, в них шаг равен GAP; если луч
//     стартовал внутри пузырька, он выходит из него без отрисовки;
//   - пузырёк, оказавшийся за рыбкой, отбрасывается (рыбка его перекрывает),
//     пузырёк перед рыбкой полупрозрачно смешивается с уже нарисованной рыбкой.
//
// ПРОИЗВОДИТЕЛЬНОСТЬ (Compatibility/ANGLE, RDP). Пресеты quality (по умолчанию 2):
//   quality 1: рыбка 48 шагов, пузырьки 32, тень 8,  каустика 4 итерации;
//   quality 2: рыбка 72 шага, пузырьки 48, тень 12, каустика 5 итераций;
//   quality 3: рыбка 96 шагов, пузырьки 64, тень 16, каустика 7 итераций.
// Юниформы fish_steps / bubble_steps / shadow_steps / light_iterations (>0)
// переопределяют пресет вручную. Оценка на пиксель при quality=2:
//   - фон (луч мимо сферы рыбки): камера ~10 sin/cos + фон/тень воды ~20 + до
//     48 шагов пузырьковой сетки (по 1 fish_hash3 = 3 sin + 2 sin/cos на
//     покачивание ≈ 5 триг. на шаг; дальность пузырьков ≈ 48×0.085 ≈ 4.1
//     мира от камеры) — типично 40–170 sin/cos;
//   - пиксель рыбки (≈15–30% кадра): до 72 шагов × SDF (тело, рот, рог,
//     хвост, 2 боковых плавника, спинной плавник, 2 глаза: ~250 арифм. операций
//     и до ~10 sin/cos на вызов) + нормаль 4×SDF + тень 12×SDF + каустика
//     5 итераций + материал/свет ≈ 90 вызовов SDF → до ~900 sin/cos и ~22 тыс.
//     арифм. на пиксель. Это тяжелее underwater_scene.gdshader (~50–100 sin/cos
//     на пиксель), поэтому для RDP/слабых GPU рекомендуется quality=1 и
//     SubViewport 320×240 (в 4 раза меньше пикселей, чем 640×480) с апскейлом;
//     draw_bubbles=false убирает реймарч пузырьков, shadow_steps=2 и
//     light_iterations=1 — самый дешёвый режим рыбки.
//   - Замер (ANGLE/D3D11, RTX 2060 SUPER, movie-writer 1280×960 = в 4 раза
//     больше пикселей, чем 640×480): 90 кадров записаны за ~6 с (≈67 мс/кадр,
//     из них ~21 мс — MJPEG-кодирование movie-writer, ~46 мс — рендер кадра);
//     quality 1/2/3 в этом тесте укладываются в шум (≈6.7–7.0 с на 90 кадров).
//     Оценка по числу пикселей: 640×480 ≈ 11–12 мс/кадр (комфортно >30 fps),
//     320×240 ≈ 3 мс/кадр — подходит для RDP.
//   - Ранние выходы: реймарч рыбки пропускается целиком, если луч не попал в
//     ограничивающую сферу; пузырьки идут только до max_distance; циклы
//     обрываются по steps/quality и по порогу попадания.
//
// ГДЕ ПРИМЕНЯТЬ: подводная сцена/фон на Oceanic-планете (вид из-под воды при
// посадке/погружении), существо в озере/океане, декоративный подводный фон
// экрана планеты или загрузки. Это НЕ фон главного меню с планетой (там
// planet_background.gdshader). Подключение: ColorRect на весь экран
// (CanvasLayer) или SubViewport 320×240; resolution = размер вьюпорта в px
// (используется только для соотношения сторон кадра).
// Цвета линейные (без source_color), экспозиция до финального clamp, поэтому
// COLOR уже трактуется как sRGB.
// ============================================================================

// --- Экран, время, качество ---
uniform vec2 resolution = vec2(640.0, 480.0);          // размер вьюпорта в px (соотношение сторон кадра)
uniform float seed = 0.0;                              // вариация фаз камеры, пузырьков и каустики
uniform float speed : hint_range(0.0, 4.0) = 1.0;      // множитель времени (0 — стоп-кадр)
uniform float time_override = -1.0;                    // >= 0 — фиксированное время, с (приоритет над TIME*speed)
uniform int quality : hint_range(1, 3) = 2;            // пресет: 1 лёгкий (RDP), 2 базовый, 3 высокий
uniform float exposure : hint_range(0.2, 4.0) = 1.0;   // экспозиция до финального clamp
uniform float max_distance : hint_range(3.0, 20.0) = 10.0; // предел реймарча пузырьков (и отсечения рыбки)

// --- Свет и переключатели ---
uniform vec3 light_dir = vec3(0.5, 2.0, 1.0);          // направление НА источник (как в референсе)
uniform bool draw_bubbles = true;                      // реймарч пузырьков вкл/выкл

// --- Ручные переопределения пресета качества (0 — взять из quality) ---
uniform int fish_steps : hint_range(0, 96) = 0;        // шагов реймарча рыбки: пресет 48/72/96 (референс 120)
uniform int bubble_steps : hint_range(0, 64) = 0;      // шагов реймарча пузырьков: пресет 32/48/64 (референс 120)
uniform int shadow_steps : hint_range(0, 16) = 0;      // шагов мягкой тени: пресет 8/12/16 (референс 30)
uniform int light_iterations : hint_range(0, 7) = 0;   // итераций турбулентного света: пресет 4/5/7 (референс 7)

// --- Цвета (линейные, БЕЗ source_color) ---
uniform vec3 body_color = vec3(1.0, 0.55, 0.10);       // тело: золотисто-оранжевый
uniform vec3 body_belly_color = vec3(1.0, 0.86, 0.56); // брюшко и светлые пятна: кремовый
uniform vec3 fin_color = vec3(1.0, 0.95, 0.86);        // плавники и хвост: белый/слоновая кость
uniform vec3 mouth_color = vec3(1.0, 0.42, 0.36);      // губы: коралловые
uniform vec3 horn_color = vec3(1.0, 0.97, 0.90);       // рог: светлый
uniform vec3 eye_color = vec3(0.20, 0.78, 0.62);       // радужка: бирюзово-зелёная
uniform vec3 bg_color = vec3(0.18, 0.48, 1.0);         // вода-фон (в референсе (0.2, 0.5, 1.0))
uniform vec3 bubble_color = vec3(0.72, 0.90, 1.0);     // оттенок пузырьков

// --- Константы ---
const float FISH_TAU = 6.28318530718;
const float FISH_PI = 3.14159265359;
const float FISH_FOCAL = 3.0;                // фокус референса: rd = normalize(vec3(uv, 3))
const float FISH_AZ_BASE = 3.14159265;       // базовый азимут: камера со стороны головы (+Z)
const float FISH_AZ_AMP = 1.75;              // амплитуда облёта по азимуту, рад
const float FISH_EL_BASE = 0.10;             // средняя высота камеры, рад
const float FISH_EL_AMP = 0.15;              // амплитуда по высоте, рад
const float FISH_DIST_BASE = 2.90;           // дистанция камеры (референс: 2 + 0.5*sin(.35t))
const float FISH_DIST_AMP = 0.30;
const float FISH_SCALE = 0.60;               // мировое масштабирование локальной SDF-рыбки
const vec3 FISH_SHIFT = vec3(0.0, -0.08, -0.25); // центрирование локальных координат рыбки
const vec3 FISH_BOUND_CENTER = vec3(0.0, 0.0, -0.28); // ограничивающая сфера в локальных координатах
const float FISH_BOUND_RADIUS = 1.05;
const float FISH_STEP_FACTOR = 0.70;         // запас шага на неединичный градиент SDF тела (до ~1.8)
const float FISH_HIT_EPS = 0.0005;           // порог попадания SDF-реймарча (локальные единицы)
const float FISH_NORMAL_EPS = 0.0002;        // eps 4-точечной нормали (референс 0.0001)
const float FISH_SHADOW_K = 8.0;             // мягкость тени
const float FISH_FOG_DENSITY = 0.07;         // туман по дистанции: 1 - exp(-k*d)
const float FISH_BUBBLE_CELL = 0.5;          // bubbleGrid референса
const float FISH_BUBBLE_GAP = 0.085;         // запас пузырька до границы ячейки (0.17 ячейки), он же макс. шаг
const float FISH_CAUSTIC_GAIN = 2.6;         // усиление турбулентного света (в референсе 0..1, тут ярче)

// ID частей (ближайшая часть в fish_map)
const float FISH_ID_BODY = 0.0;
const float FISH_ID_TAIL = 1.0;
const float FISH_ID_FIN = 2.0;
const float FISH_ID_HORN = 3.0;
const float FISH_ID_MOUTH = 4.0;
const float FISH_ID_EYE = 5.0;
const float FISH_ID_DORSAL = 6.0;

// ============================================================================
// ПРИМИТИВЫ SDF И ХЭШИ
// ============================================================================

float fish_sphere(vec3 p, float r)
{
    return length(p) - r;
}

float fish_cylinder(vec3 p, float r, float h)
{
    return max(length(p.xy) - r, abs(p.z) - h);
}

float fish_tube(vec3 p, float r, float w, float h)
{
    return max(abs(length(p.xy) - r) - w, abs(p.z) - h);
}

// Плавное объединение двух расстояний (радиус сглаживания r).
float fish_smooth_union(float a, float b, float r)
{
    float h = clamp(0.5 + 0.5 * (b - a) / r, 0.0, 1.0);
    return mix(b, a, h) - (r * h * (1.0 - h));
}

// Гладкое «окно» [lo, hi] с шириной размытия w (0→1 внутри, 0→снаружи).
float fish_smooth_bump(float lo, float hi, float w, float x)
{
    return (1.0 - smoothstep(hi - w, hi + w, x)) * smoothstep(lo - w, lo + w, x);
}

// Поворот точки на угол a (формула референса 1:1).
vec2 fish_rotate_2d(vec2 q, float a)
{
    vec2 cs = sin(a + vec2(1.57079632679, 0.0));
    return vec2(dot(q, vec2(cs.x, -cs.y)), dot(q.yx, cs));
}

// Хэш 3D (формула референса): детерминированные «случайные» числа ячеек.
vec3 fish_hash3(vec3 p)
{
    return fract(sin(p + vec3(37.0, 39.0, 41.0)) * 43758.54);
}

// Точный round-cone (конус со скруглёнными концами, классическая формула):
// отрезок a→b, радиусы r1 у a и r2 у b. Нужен для рога на лбу.
float fish_round_cone(vec3 p, vec3 a, vec3 b, float r1, float r2)
{
    vec3 ba = b - a;
    float l2 = dot(ba, ba);
    float rr = r1 - r2;
    float a2 = l2 - (rr * rr);
    float il2 = 1.0 / l2;
    vec3 pa = p - a;
    float y = dot(pa, ba);
    float z = y - l2;
    vec3 xv = (pa * l2) - (ba * y);
    float x2 = dot(xv, xv);
    float y2 = y * y * l2;
    float z2 = z * z * l2;
    float k = sign(rr) * rr * rr * x2;
    if (sign(z) * a2 * z2 > k)
    {
        return sqrt(x2 + z2) * il2 - r2;
    }
    if (sign(y) * a2 * y2 < k)
    {
        return sqrt(x2 + y2) * il2 - r1;
    }
    return (sqrt(x2 * a2 * il2) + (y * rr)) * il2 - r1;
}

// Поворот точки p (относительно начала координат) так, чтобы направление v1
// повернулось в сторону v2, но не более чем на a_max радиан (формула Родрига).
vec3 fish_rotate_to_direction_limited(vec3 v1, vec3 v2, vec3 p, float a_max)
{
    vec3 a = normalize(v1);
    vec3 b = normalize(v2);
    float c = clamp(dot(a, b), -1.0, 1.0);
    float ang = min(acos(c), a_max);
    vec3 axis = cross(a, b);
    float s = length(axis);
    if (s < 1e-5)
    {
        return p;
    }
    axis /= s;
    float ca = cos(ang);
    float sa = sin(ang);
    return (p * ca) + (cross(axis, p) * sa) + (axis * dot(axis, p) * (1.0 - ca));
}

// ============================================================================
// SDF РЫБКИ: ЧАСТИ
// Локальные координаты: голова смотрит в +Z, хвост — в -Z, верх — +Y, бок — ±X.
// ============================================================================

// Тело: основная сфера + хвостовое основание (формулы референса), SmoothUnion.
float fish_body_sdf(vec3 p)
{
    vec3 q = p;
    q.x *= 1.0 + (1.5 * (q.y + 0.2) * (q.y + 0.2));
    q.xy *= 1.0 + (0.5 * smoothstep(0.0, 0.5, -q.z));

    // хвостовое основание — вытянутая сфера, сужающаяся к хвосту
    vec3 qt = q - vec3(0.0, 0.2, (0.5 * (q.y - 0.2)) - 0.14);
    qt *= vec3(1.4, 1.7, 0.6);
    float d_tail_root = fish_sphere(qt, 0.4 - (0.2 * smoothstep(0.0, 1.5, 1.3 - q.z)));

    // основное тело — сфера с радиусом, растущим к хвостовой части
    vec3 qb = q * vec3(1.2, 1.2, 1.0 + (0.5 * smoothstep(0.0, 0.5, -q.y - q.z)));
    float d_body = fish_sphere(qb, 0.37 + smoothstep(0.0, 1.7, -q.z));

    return fish_smooth_union(d_body, d_tail_root, 0.09);
}

// Хвост: веерная мембрана в плоскости YZ с волнистым краем и синусной рябью по X.
float fish_tail_sdf(vec3 p, float t)
{
    vec3 q = p - vec3(0.0, 0.16, -0.36);
    float back = -q.z;                              // назад от основания
    float up = q.y;
    float r = length(vec2(back, up));
    float ang = atan(up, back + 1e-5);              // 0 — назад, ± — раскрытие веера (eps от atan(0,0))

    // сектор-веер: край из трёх лопастей (косинус тройного угла)
    float spread = 1.02;
    float edge = 0.58 + (0.09 * cos(3.0 * ang));
    float d_outer = r - edge;
    float d_side = (abs(ang) - spread) * r;         // верхняя оценка расстояния до боковых кромок
    float d2 = max(d_outer, d_side);

    // рябь «ткани» по X: растёт от корня к краю; толщина сужается к краю
    float wave = 0.055 * sin((6.5 * back) + (3.5 * up) + (1.2 * t)) * smoothstep(0.04, 0.55, r);
    float thick = mix(0.024, 0.008, clamp(r / 0.62, 0.0, 1.0));
    float dx = abs(q.x - wave) - thick;
    return max(d2, dx);
}

// Боковой (грудной) плавник-лист. s = +1 правый, s = -1 левый.
float fish_side_fin_sdf(vec3 p, float t, float s)
{
    vec3 q = p - vec3(s * 0.23, -0.08, 0.12);
    q.x *= s;                                       // зеркалим: «наружу» всегда +X
    float phase = (5.0 * t) + (s * 0.8);
    float flap = (0.70 * sin(phase)) - 0.15;        // взмах вверх-вниз (чаще опущен)
    float sweep = 0.55 + (0.25 * sin(phase + 1.1)); // увод назад (к хвосту)
    q.xz = fish_rotate_2d(q.xz, sweep);
    q.xy = fish_rotate_2d(q.xy, flap);

    float u = q.x;                                  // вдоль плавника от корня
    float v = q.z;                                  // поперёк (вдоль тела)
    float len = 0.34;
    float k = clamp(u / len, 0.0, 1.0);
    float halfw = 0.12 * sin(FISH_PI * pow(k, 0.7)); // лист: узкий корень → широкий → кончик
    float d2 = max(abs(v) - halfw, max(-u, u - len));

    float bend = -0.10 * k * k;                     // плавник плавно опускается к кончику
    float wave = 0.030 * sin((11.0 * u) + (5.0 * v) - (8.0 * t) + s) * k;
    float dx = abs(q.y - bend - wave) - 0.011;
    return max(d2, dx);
}

// Спинной плавник: мембрана-парус над спиной, наклоняется и рябит.
float fish_dorsal_sdf(vec3 p, float t)
{
    vec3 q = p - vec3(0.0, 0.19, -0.04);
    float up = q.y;
    float back = -q.z;
    float r = length(vec2(up, back));
    float ang = atan(back, up + 1e-5);              // 0 — вверх, + — назад (eps от atan(0,0))

    float d_ang = max(ang - 1.05, -0.42 - ang) * r; // сектор: вперёд до 0.42, назад до 1.05 рад
    float edge = 0.36 + (0.045 * cos(4.0 * ang));
    float d2 = max(r - edge, d_ang);

    float lean = 0.16 * sin((2.2 * t) + 0.6);
    float wave = (0.028 * sin((10.0 * back) + (4.0 * t)) * smoothstep(0.05, 0.32, r)) + (lean * up);
    float dx = abs(q.x - wave) - mix(0.018, 0.007, clamp(r / 0.36, 0.0, 1.0));
    return max(d2, dx);
}

// Глаза: две сферы, зеркальные по X (SDF сферы не зависит от поворота взгляда).
float fish_eye_sdf(vec3 p)
{
    vec3 q = vec3(abs(p.x) - 0.165, p.y - 0.105, p.z - 0.245);
    return fish_sphere(q, 0.085);
}

// ============================================================================
// SDF РЫБКИ: КАРТА (расстояние + ID ближайшей части)
// ============================================================================
vec2 fish_map(vec3 p, float t)
{
    // «Болтанка» пловца (референс): хвост уходит волной, голова почти на месте.
    float c = cos(2.0 * t);
    float a = -0.5 * smoothstep(-0.2, 1.1, -p.z) * c;
    p.xz = fish_rotate_2d(p.xz, (0.1 * c) + a);
    p.xy = fish_rotate_2d(p.xy, 0.5 * a);

    // Тело + хвостовое основание
    float d = fish_body_sdf(p);
    float id = FISH_ID_BODY;

    // Рот: челюсть mouthShape=sin(6t); из тела вырезается цилиндр (max(db,-cyl)),
    // поверх — губы-трубка, которые пульсируют вместе с челюстью.
    float mouth_open = 0.5 + (0.5 * sin(6.0 * t));
    vec3 pm = p - vec3(0.0, -0.035, 0.33);
    float hole = fish_cylinder(vec3(pm.xy, pm.z - 0.02), 0.040 + (0.045 * mouth_open), 0.24);
    d = max(d, -hole);                              // «max(db, -cyl)» референса
    // губы-трубка: тем же цилиндром подрезается внутренний край, когда пасть открыта
    float lips = fish_tube(pm, 0.105, 0.048, 0.085 + (0.018 * mouth_open));
    lips = max(lips, -hole);
    if (lips < d)
    {
        id = FISH_ID_MOUTH;
    }
    d = min(d, lips);

    // Рог на лбу (round-cone: основание в голове, острие вперёд-вверх)
    float horn = fish_round_cone(p, vec3(0.0, 0.2, 0.17), vec3(0.0, 0.503, 0.461), 0.095, 0.022);
    if (horn < d)
    {
        id = FISH_ID_HORN;
    }
    d = min(d, horn);

    // Хвост-веер
    float tail = fish_tail_sdf(p, t);
    if (tail < d)
    {
        id = FISH_ID_TAIL;
    }
    d = min(d, tail);

    // Боковые плавники (оба)
    float fin = min(fish_side_fin_sdf(p, t, 1.0), fish_side_fin_sdf(p, t, -1.0));
    if (fin < d)
    {
        id = FISH_ID_FIN;
    }
    d = min(d, fin);

    // Спинной плавник
    float dorsal = fish_dorsal_sdf(p, t);
    if (dorsal < d)
    {
        id = FISH_ID_DORSAL;
    }
    d = min(d, dorsal);

    // Глаза: слегка вплавляются в голову (SmoothUnion), ID — по ближайшей части
    float eye = fish_eye_sdf(p);
    if (eye < d)
    {
        id = FISH_ID_EYE;
    }
    d = fish_smooth_union(d, eye, 0.02);

    return vec2(d, id);
}

// Нормаль: 4 отсчёта по тетраэдру (референс: 4 taps, eps 0.0001 → 0.0002).
vec3 fish_normal(vec3 p, float t, float eps)
{
    vec2 k = vec2(1.0, -1.0);
    return normalize(
        (k.xyy * fish_map(p + (k.xyy * eps), t).x) +
        (k.yyx * fish_map(p + (k.yyx * eps), t).x) +
        (k.yxy * fish_map(p + (k.yxy * eps), t).x) +
        (k.xxx * fish_map(p + (k.xxx * eps), t).x));
}

// Мягкая тень (8/12/16 шагов вместо 30): марш к свету с оценкой k*h/t.
float fish_soft_shadow(vec3 ro, vec3 rd, int n_steps, float t, float maxt)
{
    float res = 1.0;
    float tt = 0.025;
    for (int i = 0; i < 16; i++)
    {
        if (i >= n_steps)
        {
            break;
        }
        float h = fish_map(ro + (rd * tt), t).x;
        res = min(res, (FISH_SHADOW_K * h) / tt);
        if (res < 0.01)
        {
            break;
        }
        tt += clamp(h, 0.02, 0.14);
        if (tt > maxt)
        {
            break;
        }
    }
    return clamp(res, 0.0, 1.0);
}

// Реймарч рыбки в локальных координатах. Возврат: x — дистанция в локальных
// единицах, y — ID части или -1 при промахе. Сначала пересечение с
// ограничивающей сферой (лучи мимо неё вообще не тратят шаги).
vec2 fish_raymarch(vec3 ro, vec3 rd, float t, int steps)
{
    vec3 oc = ro - FISH_BOUND_CENTER;
    float b = dot(oc, rd);
    float c = dot(oc, oc) - (FISH_BOUND_RADIUS * FISH_BOUND_RADIUS);
    float disc = (b * b) - c;
    if (disc < 0.0)
    {
        return vec2(-1.0, -1.0);
    }
    float sq = sqrt(disc);
    float tt = max(-b - sq, 0.02);
    float t_far = -b + sq;
    float id = -1.0;
    for (int i = 0; i < 96; i++)
    {
        if (i >= steps)
        {
            break;
        }
        vec2 h = fish_map(ro + (rd * tt), t);
        if (h.x < FISH_HIT_EPS)
        {
            id = h.y;
            break;
        }
        tt += h.x * FISH_STEP_FACTOR;
        if (tt > t_far)
        {
            break;
        }
    }
    return vec2(tt, id);
}

// ============================================================================
// СВЕТ, ФОН И ВОДА
// ============================================================================

vec3 fish_light_dir()
{
    float l2 = dot(light_dir, light_dir);
    if (l2 > 1e-6)
    {
        return light_dir / sqrt(l2);
    }
    return vec3(0.218218, 0.872872, 0.436436);      // normalize(vec3(0.5, 2, 1))
}

// Турбулентный каустический свет (getTurbulentLight референса):
// проекции точки на оси (p.yzx, p.zxy) с нормалью → координаты в «ячейке»
// 2*pi*fract(uv*0.9 + seed*0.37)-256 (аналог 2*pi*mod(uv,1) из референса);
// время t+11; на каждой итерации — колебание q (sin/cos) и вклад
// 1/length(bp/sin(qq)); финальная формула clamp(pow(abs(1.25-abs(.167+40c)),8),0,1).
// Итерации: 7 в референсе → 4/5/7 по quality. Возврат 0..1.
float fish_turbulent_light(vec3 pos, vec3 nor, float t, int iterations)
{
    vec2 uv2 = vec2(dot(pos.yzx, nor), dot(pos.zxy, nor));
    vec2 bp = (FISH_TAU * fract(uv2 * 0.9 + vec2(seed * 0.37))) - 256.0;
    vec2 q = bp;
    float c = 0.0;
    float tt = t + 11.0;
    for (int n = 0; n < 7; n++)
    {
        if (n >= iterations)
        {
            break;
        }
        float ft = tt * (1.0 - (3.5 / float(n + 1)));
        q = bp + vec2(cos(ft - q.x) + sin(ft + q.y), sin(ft - q.y) + cos(ft + q.x));
        vec2 sn = abs(sin(q + vec2(ft, -ft) + vec2(float(n) * 1.7)));
        c += 1.0 / length(bp / max(sn, vec2(0.08)));
    }
    return clamp(pow(abs(1.25 - abs(0.167 + (40.0 * c))), 8.0), 0.0, 1.0);
}

// «Тень воды» (WaterShadow референса): синусные каустические полосы по
// азимуту и высоте луча; видны только в верхней полусфере (rd.y > 0.5).
float fish_water_shadow(vec3 rd, float t)
{
    float el = asin(clamp(rd.y, -1.0, 1.0));
    float az = atan(rd.x, rd.z + 1e-6);
    float stripes = sin((az * 10.0) + (2.2 * sin((el * 7.0) + (t * 0.5))) + (t * 0.4));
    stripes *= sin((el * 16.0) + (2.0 * sin((az * 6.0) - (t * 0.35))) - (t * 0.3));
    stripes = smoothstep(0.25, 0.95, (stripes * 0.5) + 0.5);
    return smoothstep(0.5, 1.0, rd.y) * stripes * 0.04;
}

// Фон (BackgroundColor референса): синий градиент по rd.y, модуляция gd
// (синусные полосы от азимута и высоты) и полосы тени воды сверху.
vec3 fish_background(vec3 rd, float t)
{
    float el = asin(clamp(rd.y, -1.0, 1.0));
    float az = atan(rd.x, rd.z + 1e-6);
    float gd = sin((az * 7.0) + (2.0 * sin((el * 5.0) + (t * 0.25))) + (t * 0.18));
    gd *= sin((el * 11.0) - (1.5 * sin((az * 4.0) - (t * 0.2))) + 1.3);
    vec3 col = bg_color * (0.24 + (0.44 * (rd.y + 1.0) * (rd.y + 1.0))) * (1.0 + (gd * 0.05));
    col += vec3(0.75, 0.90, 1.0) * (fish_water_shadow(rd, t) * 9.0);
    return col;
}

// ============================================================================
// МАТЕРИАЛЫ И ЗАЛИВКА РЫБКИ
// ============================================================================

// Глаз: белок, бирюзово-зелёная радужка, зрачок, блик; взгляд поворачивается
// к камере не более чем на 0.55 рад (RotateToDirectionLimited референса);
// мигание — веко цвета кожи закрывает глаз примерно раз в 2.4 с.
vec3 fish_eye_albedo(vec3 ph, vec3 ro_l, float t)
{
    float s = (ph.x >= 0.0) ? 1.0 : -1.0;
    vec3 ec = vec3(0.165, 0.105, 0.245);            // центр правого глаза
    vec3 pe = vec3((s * ph.x) - ec.x, ph.y - ec.y, ph.z - ec.z);
    vec3 base_dir = normalize(vec3(0.62, 0.08, 0.78)); // взгляд «наружу-вперёд»
    vec3 cam_m = vec3(s * ro_l.x, ro_l.y, ro_l.z);      // камера в зеркальной системе глаза
    vec3 target = normalize(cam_m - ec);
    // Обратный поворот: точка глазного яблока, оказавшаяся на оси взгляда
    // (base_dir после поворота глаза на угол до 0.55 рад в сторону камеры).
    vec3 pr = fish_rotate_to_direction_limited(target, base_dir, pe, 0.55);
    float ca = dot(normalize(pr), base_dir);

    float iris = smoothstep(0.740, 0.800, ca);      // ~0.64–0.74 рад от оси взгляда
    float pupil = smoothstep(0.900, 0.925, ca);     // ~0.39–0.45 рад
    vec3 col = vec3(0.95, 0.94, 0.90);
    col = mix(col, eye_color, iris);
    col = mix(col, vec3(0.03, 0.03, 0.04), pupil);

    // блик — маленькая белая точка чуть выше и сбоку от оси взгляда
    vec3 glint_dir = normalize(base_dir + vec3(0.20, 0.38, 0.12));
    float glint = smoothstep(0.975, 0.992, dot(normalize(pr), glint_dir));
    col = mix(col, vec3(1.0), glint);

    // мигание: пик закрытия при fract(t/2.4 + 0.08) = 0.5 (t ≈ 1.0, 3.4, 5.8 … с)
    float bp = abs(fract((t / 2.4) + 0.08) - 0.5);
    float blink = 1.0 - smoothstep(0.0, 0.055, bp);
    float lid_y = 0.105 - (0.24 * blink);           // граница века (локальный Y глаза)
    float lid = smoothstep(lid_y - 0.012, lid_y + 0.012, pe.y);
    vec3 skin = mix(body_color * vec3(0.90, 0.84, 0.80), body_belly_color, 0.12);
    col = mix(col, skin, lid);
    float lash = (1.0 - smoothstep(0.0, 0.012, abs(pe.y - lid_y))) * smoothstep(0.02, 0.25, blink);
    col = mix(col, vec3(0.10, 0.05, 0.04), lash * 0.7);
    return col;
}

// Альбедо по ID части (p — в «плавающих» локальных координатах, ph — с
// восстановленным положением головы: снят общий доворот тела 0.1*cos(2t)).
vec3 fish_albedo(vec3 p, vec3 ph, vec3 ro_l, float id, float t)
{
    if (id == FISH_ID_EYE)
    {
        return fish_eye_albedo(ph, ro_l, t);
    }
    if (id == FISH_ID_MOUTH)
    {
        // губы: спереди ярче, внутренняя стенка кольца темнее (глубина пасти)
        float front = smoothstep(0.31, 0.45, ph.z);
        vec3 col = mix(mouth_color * vec3(0.78, 0.62, 0.62), mouth_color, front);
        float inner = smoothstep(0.072, 0.052, length((ph - vec3(0.0, -0.035, 0.33)).xy));
        return mix(col, mouth_color * vec3(0.36, 0.17, 0.19), inner);
    }
    if (id == FISH_ID_HORN)
    {
        // рог: от тёплого основания к светлому острию
        float k = clamp(dot(ph - vec3(0.0, 0.2, 0.17), vec3(0.0, 0.722, 0.692)) / 0.42, 0.0, 1.0);
        vec3 base = mix(body_color, horn_color, 0.5);
        return mix(base, horn_color, smoothstep(0.05, 0.6, k));
    }
    if (id == FISH_ID_TAIL)
    {
        // хвост-веер: оранжевый корень → белый край + лучи-складки
        vec3 q = p - vec3(0.0, 0.16, -0.36);
        float r = length(vec2(-q.z, q.y));
        float ang = atan(q.y, -q.z + 1e-5);
        float tr = smoothstep(0.08, 0.56, r);
        vec3 col = mix(body_color * vec3(1.0, 0.82, 0.62), fin_color, tr);
        float rays = 0.5 + (0.5 * sin((ang * 17.0) + (1.2 * sin((r * 9.0) - (2.0 * t)))));
        return col * mix(0.86, 1.04, rays * tr);
    }
    if (id == FISH_ID_FIN || id == FISH_ID_DORSAL)
    {
        // плавники: радиальный градиент от тела (оранжевый) к кончикам (белый)
        float rr = length(p - vec3(0.0, -0.02, 0.05));
        float tf = smoothstep(0.24, 0.52, rr);
        return mix(body_color * vec3(1.0, 0.84, 0.66), fin_color, tf);
    }

    // Тело: золотисто-оранжевая спина, кремовое брюшко, светлые пятна-чешуйки.
    float belly = smoothstep(-0.03, -0.24, ph.y);
    vec3 col = body_color;
    float back = smoothstep(0.04, 0.26, ph.y);
    col = mix(col, body_color * vec3(0.88, 0.70, 0.58), back * 0.45);
    col = mix(col, body_belly_color, belly * 0.88);

    float wave = sin((ph.z * 11.0) + (2.5 * sin((ph.y * 8.0) + 0.5)) + (1.3 * sign(ph.x)));
    float px = (abs(ph.x) * 7.0) + (0.9 * ph.y) - (0.55 * ph.z);
    float patch = fish_smooth_bump(0.20, 0.95, 0.20, px + (0.35 * wave));
    col = mix(col, body_belly_color, patch * 0.60 * smoothstep(-0.20, 0.10, ph.y));

    float spots = fish_smooth_bump(0.15, 0.75, 0.16,
        (ph.z * 6.0) + (abs(ph.x) * 10.0) - (1.2 * ph.y) + (0.6 * sin(ph.y * 14.0)));
    col = mix(col, body_color * vec3(0.82, 0.52, 0.42), spots * back * 0.45);

    // полость рта (вырезана цилиндром из тела) — тёмная, чтобы читалась как отверстие
    vec3 pm = ph - vec3(0.0, -0.035, 0.33);
    float in_mouth = ((length(pm.xy) < 0.100) && (ph.z < 0.355)) ? 1.0 : 0.0;
    col = mix(col, mouth_color * vec3(0.22, 0.10, 0.12), in_mouth);
    return col;
}

// Заливка рыбки: нормаль, альбедо, мягкая тень, каустический свет, спекуляр
// pow 32, отражение фона по Френелю. Туман добавляется в fragment().
vec3 fish_shade(vec3 p, vec3 ro_l, vec3 rd, float id, float t, int sh_steps, int light_iters)
{
    vec3 n = fish_normal(p, t, FISH_NORMAL_EPS);

    // координаты головы без общего доворота тела (для рта, глаз, рога, узора)
    vec3 ph = p;
    ph.xz = fish_rotate_2d(ph.xz, -0.1 * cos(2.0 * t));

    vec3 albedo = fish_albedo(p, ph, ro_l, id, t);
    vec3 l = fish_light_dir();
    float is_eye = (id == FISH_ID_EYE) ? 1.0 : 0.0;
    float is_fin = ((id == FISH_ID_FIN) || (id == FISH_ID_DORSAL) || (id == FISH_ID_TAIL)) ? 1.0 : 0.0;

    // мягкая тень от собственных частей (лучи к свету)
    float sh = fish_soft_shadow(p + (n * 0.02), l, sh_steps, t, 2.4);

    // турбулентная каустика (число итераций 4/5/7 задаёт пресет quality)
    float caust = 0.0;
    if (light_iters > 0)
    {
        caust = fish_turbulent_light(p, n, t, light_iters);
    }

    float ndl = max(dot(n, l), 0.0);
    // заполняющий свет воды: сверху сине-бирюзовый, снизу тёмный
    vec3 amb = mix(vec3(0.11, 0.17, 0.27), vec3(0.36, 0.50, 0.64), 0.5 + (0.5 * n.y));
    vec3 sun_tint = vec3(1.0, 0.95, 0.86);
    vec3 light = (amb * (1.0 + (0.20 * is_fin))) + (sun_tint * (ndl * (0.22 + (0.78 * sh))));
    // тонкие мембраны (плавники, хвост) просвечивают: мягкая подсветка со всех сторон
    light += sun_tint * (is_fin * (0.26 + (0.30 * sh)) * (0.60 + (0.40 * (0.5 + (0.5 * n.y)))));
    // каустическая подсветка (сильнее на верхних гранях, гаснет в тени)
    light += bg_color * (caust * FISH_CAUSTIC_GAIN * (0.30 + (0.70 * max(n.y, 0.0))) * (0.30 + (0.70 * sh)));

    vec3 col = albedo * light;

    // отражение фона по Френелю (у глаза и тонких плавников слабее)
    float ndv = max(dot(n, -rd), 0.0);
    float fres = 0.04 + (0.96 * pow(1.0 - ndv, 4.0));
    vec3 env = fish_background(reflect(rd, n), t);
    float env_k = mix(0.24, 0.06, max(is_eye, is_fin * 0.85));
    col = mix(col, env, fres * env_k);

    // блик: pow 32 (у глаза чуть ярче)
    vec3 hv = normalize(l - rd);
    float spec = pow(max(dot(n, hv), 0.0), 32.0) * (0.25 + (0.75 * sh));
    col += sun_tint * (spec * mix(0.85, 2.0, is_eye));

    return col;
}

// ============================================================================
// ПУЗЫРЬКИ: СЕТКА 0.5 + РЕЙМАРЧ
// ============================================================================

// SDF сетки пузырьков (bubbleGrid = 0.5): ячейка → fish_hash3 → сфера радиуса
// 0.035–0.095 ячейки; каждая ячейка поднимает пузырёк со своей фазой (fract от
// времени) и покачивает по X/Z. Пузырьки гарантированно сидят внутри ячейки:
// запас до границы ≥ FISH_BUBBLE_GAP (0.17 ячейки = 0.085 мира), поэтому шаг
// реймарча ограничен этой величиной и не перепрыгивает чужой пузырёк.
float fish_bubble_sdf(vec3 p, float t)
{
    float cs = FISH_BUBBLE_CELL;
    vec3 g = p / cs;
    vec3 id = floor(g);
    vec3 f = fract(g) - 0.5;
    vec3 h = fish_hash3(id + vec3(seed * 17.0, seed * 5.0, seed * 11.0));

    // подъём: пузырёк скользит по Y ячейки снизу вверх и зацикливается
    float phase = fract((t * (0.16 + (0.20 * h.z))) + h.x);
    float sway_x = 0.015 * sin((t * 1.7) + (h.z * 37.0));
    float sway_z = 0.012 * cos((t * 1.3) + (h.y * 41.0));
    vec3 c = vec3((h.y - 0.5) * 0.24 + sway_x, (phase - 0.5) * 0.44, (h.z - 0.5) * 0.24 + sway_z);
    float r = 0.035 + (0.060 * h.y * h.y);          // радиус в долях ячейки (0.035..0.095)
    float d = (length(f - c) - r) * cs;

    // пустая ячейка (≈30%): шаг равен запасу до границы
    float exists = step(0.30, h.x);
    return mix(FISH_BUBBLE_GAP, d, exists);
}

// Реймарч пузырьков от камеры до max_distance (32/48/64 шагов вместо 120).
// Шаг = min(d, FISH_BUBBLE_GAP): внутри ячейки — точный шаг сферы, в пустой
// ячейке — гарантированный запас; перепрыгнуть пузырёк через границу нельзя.
float fish_bubble_march(vec3 ro, vec3 rd, float t, int steps, float tmax)
{
    float tt = 0.45;
    float hit = -1.0;
    for (int i = 0; i < 64; i++)
    {
        if (i >= steps)
        {
            break;
        }
        float d = fish_bubble_sdf(ro + (rd * tt), t);
        if (d < 0.0025)
        {
            if (d > -0.02)
            {
                hit = tt;
                break;
            }
            // луч оказался внутри пузырька — выходим из него без отрисовки
            tt += (-d) + 0.01;
        }
        else
        {
            tt += min(d, FISH_BUBBLE_GAP);
        }
        if (tt > tmax)
        {
            break;
        }
    }
    return hit;
}

// Заливка пузырька: нормаль (4 отсчёта), Френель, отражение фона, блик.
// Возврат: rgb — цвет, a — прозрачность смешивания с тем, что за пузырьком.
vec4 fish_bubble_shade(vec3 p, vec3 rd, float t)
{
    const float e = 0.003;
    vec2 k = vec2(1.0, -1.0);
    vec3 n = normalize(
        (k.xyy * fish_bubble_sdf(p + (k.xyy * e), t)) +
        (k.yyx * fish_bubble_sdf(p + (k.yyx * e), t)) +
        (k.yxy * fish_bubble_sdf(p + (k.yxy * e), t)) +
        (k.xxx * fish_bubble_sdf(p + (k.xxx * e), t)));
    float ndv = max(dot(n, -rd), 0.0);
    float fres = pow(1.0 - ndv, 3.0);
    vec3 env = fish_background(reflect(rd, n), t);
    vec3 l = fish_light_dir();
    vec3 hv = normalize(l - rd);
    float spec = pow(max(dot(n, hv), 0.0), 64.0);
    vec3 col = (env * (0.55 + (0.45 * fres))) + (bubble_color * (0.25 + (0.55 * fres)))
        + (vec3(1.0, 0.97, 0.90) * (spec * 1.8));
    float alpha = clamp(0.18 + (0.50 * fres) + (0.55 * spec), 0.0, 0.90);
    return vec4(col, alpha);
}

// ============================================================================
// FRAGMENT
// ============================================================================
void fragment()
{
    vec2 res = max(resolution, vec2(1.0));
    // Координаты кадра как в Shadertoy: x ∈ ±aspect/2, y ∈ ±0.5, ось Y вверх.
    // Берутся из UV канваса (0..1 по прямоугольнику ColorRect) и resolution
    // (только для соотношения сторон): так кадр не зависит от того, во сколько
    // раз физический буфер окна больше логического (window/stretch).
    float fish_aspect = res.x / res.y;
    vec2 uv = vec2((UV.x - 0.5) * fish_aspect, 0.5 - UV.y);

    // Время: фиксированное (>= 0) или TIME * speed.
    float t = (time_override >= 0.0) ? time_override : (TIME * speed);

    // Пресеты качества и ручные переопределения (0 — из пресета).
    int q = clamp(quality, 1, 3);
    int f_steps = (q == 1) ? 48 : ((q == 2) ? 72 : 96);
    int b_steps = (q == 1) ? 32 : ((q == 2) ? 48 : 64);
    int sh_steps = (q == 1) ? 8 : ((q == 2) ? 12 : 16);
    int l_it = (q == 1) ? 4 : ((q == 2) ? 5 : 7);
    if (fish_steps > 0)
    {
        f_steps = clamp(fish_steps, 8, 96);
    }
    if (bubble_steps > 0)
    {
        b_steps = clamp(bubble_steps, 8, 64);
    }
    if (shadow_steps > 0)
    {
        sh_steps = clamp(shadow_steps, 2, 16);
    }
    if (light_iterations > 0)
    {
        l_it = clamp(light_iterations, 1, 7);
    }

    // Камера: авто-облёт по азимуту и высоте (синусоиды от времени; seed — фаза).
    // viewMatrix = RotY(az) * RotX(el), ro = V*(0,0,-dist), rd = V*norm(uv, 3).
    float ph_s = seed * FISH_TAU;
    float az = FISH_AZ_BASE + (FISH_AZ_AMP * sin((t * 0.21) + ph_s))
        + (0.22 * sin((t * 0.47) + 1.3 + (ph_s * 0.5)));
    float el = FISH_EL_BASE + (FISH_EL_AMP * sin((t * 0.16) + 1.1 + (ph_s * 0.37)));
    float ca = cos(az);
    float sa = sin(az);
    float ce = cos(el);
    float se = sin(el);
    vec3 uu = vec3(ca, 0.0, -sa);                   // V*(1,0,0)
    vec3 vv = vec3(se * sa, ce, se * ca);           // V*(0,1,0)
    vec3 ww = vec3(ce * sa, -se, ce * ca);          // V*(0,0,1) — направление взгляда
    float cam_dist = FISH_DIST_BASE + (FISH_DIST_AMP * sin(0.35 * t));
    vec3 ro = -ww * cam_dist;
    vec3 rd = normalize((uu * uv.x) + (vv * uv.y) + (ww * FISH_FOCAL));

    // Фон
    vec3 bg = fish_background(rd, t);
    vec3 col = bg;

    // Рыбка: лёгкое покачивание в воде + реймарч в локальном пространстве.
    vec3 fish_pos = vec3(0.07 * sin(t * 0.55), 0.045 * sin((t * 0.9) + 0.7), 0.0);
    vec3 ro_l = ((ro - fish_pos) / FISH_SCALE) + FISH_SHIFT;
    vec2 hit = fish_raymarch(ro_l, rd, t, f_steps);
    bool fish_hit = false;
    float fish_dist = max_distance;
    if (hit.y >= 0.0)
    {
        float dist_world = hit.x * FISH_SCALE;
        if (dist_world < max_distance)
        {
            fish_hit = true;
            fish_dist = dist_world;
            vec3 p = ro_l + (rd * hit.x);
            vec3 fish_col = fish_shade(p, ro_l, rd, hit.y, t, sh_steps, l_it);
            // туман по дистанции: подмес фона воды
            float fog = 1.0 - exp(-FISH_FOG_DENSITY * dist_world);
            col = mix(fish_col, bg * 0.92, clamp(fog, 0.0, 1.0));
        }
    }

    // Пузырьки: только если включены; пузырёк за рыбкой отбрасывается.
    if (draw_bubbles)
    {
        float tb = fish_bubble_march(ro, rd, t, b_steps, max_distance);
        if ((tb > 0.0) && (!fish_hit || (tb < fish_dist)))
        {
            vec4 bc = fish_bubble_shade(ro + (rd * tb), rd, t);
            float fade = exp(-0.10 * tb);
            col = mix(col, bc.rgb, clamp(bc.a * fade, 0.0, 0.92));
        }
    }

    // Экспозиция и финальный clamp.
    col = max(col * exposure, vec3(0.0));
    COLOR = vec4(clamp(col, 0.0, 1.0), 1.0);
}
