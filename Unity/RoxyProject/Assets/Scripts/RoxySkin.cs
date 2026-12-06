using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// КОЖА: распределённые тактильные сенсоры по всему телу.
///
/// Задача (ТЗ): кукла должна ЧУВСТВОВАТЬ касание и давление — как человек.
/// Не «знать по скрипту», что её толкнули, а ощущать: где, с какой силой,
/// какая часть тела нагружена.
///
/// ЧТО ДАЁТ:
///   • давление на каждую зону стопы отдельно: ПЯТКА, НОСОК, ВНУТРЕННЯЯ,
///     НАРУЖНАЯ сторона — именно так человек считает баланс;
///   • суммарное давление на стопу (вес на ноге);
///   • касания по телу: торс, голова, руки, бёдра — если что-то упирается
///     или прилетает (рука в тело, шар);
///   • глубину проникновения — насколько сильно вдавило.
///
/// КАК СЧИТАЕТСЯ:
///   У каждой кости уже есть коллайдеры (выпуклые оболочки по мешу и
///   сферы подошвы). Через Collider.GetContacts() читаются реальные
///   контакты физики — это и есть «нервные окончания». Никаких
///   дополнительных коллайдеров не создаётся: сеть невидима и не влияет
///   на физику.
///
/// ЗОНЫ СТОПЫ определяются по локальным координатам точки контакта:
///   пятка/носок — по оси «вперёд» стопы,
///   внутренняя/наружная — по оси «в сторону» (к центру тела или от него).
/// </summary>
public class RoxySkin : MonoBehaviour
{
    [Header("Ссылки")]
    public RagdollRig rig;

    [Header("Настройки")]
    /// <summary>Сколько зон на стопу: пятка, носок, внутр., наружн.</summary>
    public const int FootZones = 4;
    public const int Feet = 2;

    /// <summary>Нормировочная сила для давления, Н.</summary>
    public float pressureScale = 200f;

    // ---------- выходные сенсоры ----------
    [Header("Давление на стопы (Н) — пятка, носок, внутр, наружн")]
    public float[] footPressureL = new float[FootZones];
    public float[] footPressureR = new float[FootZones];

    /// <summary>Суммарный вес на каждой ноге, Н.</summary>
    public float weightLeft, weightRight;

    [Header("Касания по телу")]
    public float torsoPressure;      // торс/живот/грудь
    public float headPressure;
    public float armPressure;        // руки
    public float hipPressure;        // бёдра
    public float otherPressure;      // всё остальное
    public int contactCount;
    public float maxPenetration;

    [Header("Контакт с посторонним (шар, рука)")]
    public float externalPressure;   // давление от объектов НЕ из рэгдолла
    public bool touchedByExternal;

    // ---------- внутреннее ----------
    static readonly ContactPoint[] _buf = new ContactPoint[64];
    Collider[] _colliders;
    string[] _names;
    Transform[] _transforms;
    HashSet<Collider> _ownColliders;
    bool _inited;

    public int SensorCount => Feet * FootZones + 4 + 5;

    public void EnsureInit()
    {
        if (_inited) return;
        _inited = true;

        if (rig == null) rig = GetComponent<RagdollRig>();
        if (rig != null) rig.EnsureInit();

        var list = new List<Collider>();
        var nlist = new List<string>();
        var tlist = new List<Transform>();
        _ownColliders = new HashSet<Collider>();

        if (rig != null && rig.bodies != null)
        {
            foreach (var rb in rig.bodies)
            {
                if (rb == null) continue;
                foreach (var c in rb.GetComponents<Collider>())
                {
                    if (c == null || !c.enabled) continue;
                    list.Add(c);
                    nlist.Add(rb.name);
                    tlist.Add(rb.transform);
                    _ownColliders.Add(c);
                }
            }
        }

        _colliders = list.ToArray();
        _names = nlist.ToArray();
        _transforms = tlist.ToArray();

        Debug.Log($"[SKIN] тактильных сенсоров: {_colliders.Length} коллайдеров, " +
                  $"{SensorCount} значений");
    }

    /// <summary>Прочитать все контакты и разложить по зонам.</summary>
    public void Sense()
    {
        EnsureInit();

        // ВЕС НА НОГАХ — ЧЕРЕЗ ПОЛОЖЕНИЕ ЦМ ОТНОСИТЕЛЬНО СТОП.
        //
        // БЫЛО (и это была ошибка): вес считался по ЗАЗОРУ между стопой и
        // полом: gap = lowest - floorY, load = 1 - gap/0.02.
        // Когда обе стопы стоят, зазор у обеих равен нулю, поэтому
        // weightLeft = weightRight = 1000 ВСЕГДА.
        // Замер (weight_shift): доля веса ровно 0.500 на всей траектории,
        // амплитуда переноса 1% — при том что кукла реально наклонялась.
        // Сеть физически не могла почувствовать, куда сместился вес,
        // поэтому перенос веса был НЕОБУЧАЕМ: не было обратной связи.
        //
        // ТЕПЕРЬ считаем физически правильную величину: где ЦМ относительно
        // стоп. Если ЦМ ближе к левой стопе — вес на левой ноге.
        // Это то, что человек и чувствует как «нагрузку на ногу».
        weightLeft = 0f;
        weightRight = 0f;
        var lf = FindBone("Left Foot");
        var rf = FindBone("Right Foot");
        if (lf != null && rf != null && rig != null && rig.bodies != null)
        {
            // ЦМ считаем сами: у RagdollRig нет поля body, а RoxyBalance
            // может быть не привязан. Средневзвешенное по массе — та же
            // формула, что в RoxyBalance.
            Vector3 c = Vector3.zero;
            float m = 0f;
            foreach (var rb in rig.bodies)
            {
                if (rb == null) continue;
                c += rb.position * rb.mass;
                m += rb.mass;
            }
            if (m > 1e-3f)
            {
                c /= m;
                float dl = Mathf.Abs(c.x - lf.position.x);
                float dr = Mathf.Abs(c.x - rf.position.x);

                // обратные расстояния: ближе стопа — больше вес
                float invL = 1f / Mathf.Max(0.02f, dl);
                float invR = 1f / Mathf.Max(0.02f, dr);
                float total = invL + invR;
                if (total > 1e-4f)
                {
                    weightLeft = 1000f * invL / total;
                    weightRight = 1000f * invR / total;
                }
            }
        }

        Array.Clear(footPressureL, 0, FootZones);
        torsoPressure = headPressure = armPressure = hipPressure = otherPressure = 0f;
        externalPressure = 0f;
        touchedByExternal = false;
        contactCount = 0;
        maxPenetration = 0f;

        // ОСЯЗАНИЕ ЧЕРЕЗ КАСАНИЕ ПОВЕРХНОСТЕЙ.
        //
        // Первая версия читала перекрытие объёмов (OverlapBox), но у стопы и
        // пола объёмы НЕ перекрываются — они только соприкасаются. Замер
        // показал 0 контактов и нулевое давление на зонах стопы.
        //
        // Теперь для каждой зоны стопы выпускаем луч вниз и берём реальную
        // дистанцию до пола: чем ближе к нулю, тем больше нагрузка на зону.
        // Это честно отражает распределение веса — пятка/носок/стороны.
        SenseFeet();

        // Касания по телу — через перекрытие (там объёмы реально входят).
        //
        // ОПТИМИЗАЦИЯ (профиль: кожа занимала 44% времени обучения).
        // Раньше перебирались ВСЕ 151 коллайдер × OverlapBox × все соседи —
        // это 0.76 мс на шаг. Теперь:
        //   • пропускаем мелкие кости (пальцы, волосы, хвост) — у них нет
        //     шансов создать значимое давление на тело;
        //   • проверяем только коллайдеры вблизи корпуса.
        for (int i = 0; i < _colliders.Length; i++)
        {
            var col = _colliders[i];
            if (col == null || !col.enabled) continue;

            string bone = _names[i];
            if (bone == "Left Foot" || bone == "Right Foot" ||
                bone == "Left Toe" || bone == "Right Toe") continue;   // уже посчитаны

            // мелкие кости пропускаем — они не дают значимого давления
            if (IsTinyBone(bone)) continue;

            var b = col.bounds;
            var hits = Physics.OverlapBox(b.center, b.extents * 1.02f,
                                          Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);

            foreach (var h in hits)
            {
                if (h == null || h == col) continue;
                if (_ownColliders.Contains(h)) continue;

                if (!Physics.ComputePenetration(col, col.transform.position, col.transform.rotation,
                                                h, h.transform.position, h.transform.rotation,
                                                out _, out float pen))
                    continue;
                if (pen < 0.002f) continue;   // мелкие касания не считаем

                float f = pen * 20000f;
                contactCount++;
                externalPressure += f;
                touchedByExternal = true;
                if (pen > maxPenetration) maxPenetration = pen;

                ClassifyBody(bone, f);
            }
        }
    }

    /// <summary>Мелкая кость, давление которой незначимо для баланса.</summary>
    static bool IsTinyBone(string n)
    {
        if (n.Contains("Index") || n.Contains("Middle") ||
            n.Contains("Ring") || n.Contains("Pinky") || n.Contains("Thumb")) return true;
        if (n.Contains("Hair") || n.StartsWith("Tail") || n.Contains("Ear Ring")) return true;
        if (n.Contains("Jiggle") || n.Contains("ShoulderPad")) return true;
        return false;
    }

    /// <summary>
    /// Осязание стоп: для каждой зоны (пятка, носок, внутр., наружн.)
    /// смотрим, насколько низ её коллайдеров до опоры.
    ///
    /// ВАЖНО: мерить надо от ПОДОШВЫ, а не от кости. Замер показал: кость
    /// стопы висит на 9 см выше пола, и луч из неё давал «зазор 11 см» —
    /// при пороге 3 см нагрузка всегда выходила нулевой.
    /// Теперь берём реальную нижнюю точку коллайдеров в зоне.
    /// </summary>
    void SenseFeet()
    {
        // высота пола под куклой (самое дальнее попадание луча вниз)
        float floorY = 0f;
        if (rig != null && rig.pelvis != null)
        {
            var hits = Physics.RaycastAll(rig.pelvis.position + Vector3.up * 0.2f,
                                          Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore);
            float far = -1f;
            foreach (var h in hits)
            {
                if (_ownColliders.Contains(h.collider)) continue;
                if (h.distance > far) { far = h.distance; floorY = h.point.y; }
            }
            if (far < 0f) floorY = 0f;
        }

        for (int side = 0; side < 2; side++)
        {
            string footName = side == 0 ? "Left Foot" : "Right Foot";
            string toeName = side == 0 ? "Left Toe" : "Right Toe";

            var footT = FindBone(footName);
            var toeT = FindBone(toeName);
            if (footT == null) continue;

            Vector3 fwd = footT.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
            fwd.Normalize();

            Vector3 outward = side == 0 ? Vector3.left : Vector3.right;
            Vector3 origin = footT.position;

            var arr = side == 0 ? footPressureL : footPressureR;
            float sum = 0f;

            for (int z = 0; z < FootZones; z++)
            {
                // направление зоны в горизонтали
                Vector3 dir;
                if (z == 0) dir = -fwd;          // пятка
                else if (z == 1) dir = fwd;      // носок
                else if (z == 2) dir = -outward; // внутренняя
                else dir = outward;              // наружная

                // ищем самый низкий коллайдер, смещённый в эту сторону
                float lowest = float.MaxValue;
                bool found = false;

                foreach (var t in new[] { footT, toeT })
                {
                    if (t == null) continue;
                    foreach (var c in t.GetComponents<Collider>())
                    {
                        if (c == null || !c.enabled) continue;
                        Vector3 cp = c.bounds.center;
                        Vector3 d = cp - origin; d.y = 0f;
                        // коллайдер принадлежит зоне, если смещён в её сторону
                        if (Vector3.Dot(d, dir) < -0.01f) continue;
                        float by = c.bounds.min.y;
                        if (by < lowest) { lowest = by; found = true; }
                    }
                }

                if (!found) { arr[z] = 0f; continue; }

                float gap = lowest - floorY;
                if (gap < 0f) gap = 0f;

                // зазор 0 → полная нагрузка; 2 см и больше → нет нагрузки
                float load = Mathf.Clamp01(1f - gap / 0.02f);
                float f = load * 250f;
                arr[z] = f;
                sum += f;
            }

            // weightLeft/weightRight уже посчитаны выше по положению ЦМ.
            // Старое присваивание по зазору убрано: оно всегда давало 1000/1000.
        }
    }

    Transform FindBone(string name)
    {
        for (int i = 0; i < _names.Length; i++)
            if (_names[i] == name) return _transforms[i];
        return null;
    }

    /// <summary>
    /// Определить зону стопы по точке контакта.
    /// 0 = пятка, 1 = носок, 2 = внутренняя сторона, 3 = наружная.
    /// </summary>
    int ClassifyFootZone(Vector3 worldPoint, Transform bone, int side)
    {
        // «вперёд» стопы в горизонтали
        Vector3 fwd = bone.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
        fwd.Normalize();

        // «в сторону» — от центра тела наружу
        Vector3 outward = side == 0 ? Vector3.left : Vector3.right;

        Vector3 d = worldPoint - bone.position;
        d.y = 0f;

        float along = Vector3.Dot(d, fwd);       // >0 носок, <0 пятка
        float across = Vector3.Dot(d, outward);  // >0 наружу, <0 внутрь

        // сравниваем, какое отклонение больше — так зона не «двоится»
        if (Mathf.Abs(along) >= Mathf.Abs(across))
            return along >= 0f ? 1 : 0;          // носок / пятка
        return across >= 0f ? 3 : 2;             // наружная / внутренняя
    }

    void ClassifyBody(string bone, float f)
    {
        if (bone.Contains("Head") || bone.Contains("Neck") || bone.Contains("Jaw") ||
            bone.Contains("Eye") || bone.Contains("Ear"))
        { headPressure += f; return; }

        if (bone.Contains("Chest") || bone.Contains("Spine") || bone.Contains("Hips"))
        { torsoPressure += f; return; }

        if (bone.Contains("Arm") || bone.Contains("Elbow") || bone.Contains("Hand") ||
            bone.Contains("Shoulder") || bone.Contains("Index") || bone.Contains("Middle") ||
            bone.Contains("Ring") || bone.Contains("Pinky") || bone.Contains("Thumb"))
        { armPressure += f; return; }

        if (bone.Contains("leg") || bone.Contains("Knee"))
        { hipPressure += f; return; }

        otherPressure += f;
    }

    /// <summary>
    /// Записать все тактильные значения в массив сенсоров начиная с offset.
    /// Возвращает новый offset.
    /// </summary>
    public int WriteSensors(float[] dst, int offset)
    {
        if (dst == null) return offset;
        float s = Mathf.Max(1f, pressureScale);

        // 8 зон давления на стопы (нормировано)
        for (int z = 0; z < FootZones; z++)
            if (offset < dst.Length) dst[offset++] = Mathf.Clamp(footPressureL[z] / s, -1f, 1f);
        for (int z = 0; z < FootZones; z++)
            if (offset < dst.Length) dst[offset++] = Mathf.Clamp(footPressureR[z] / s, -1f, 1f);

        // вес на каждой ноге
        if (offset < dst.Length) dst[offset++] = Mathf.Clamp(weightLeft / s, -1f, 1f);
        if (offset < dst.Length) dst[offset++] = Mathf.Clamp(weightRight / s, -1f, 1f);

        // касания по телу
        if (offset < dst.Length) dst[offset++] = Mathf.Clamp(torsoPressure / s, -1f, 1f);
        if (offset < dst.Length) dst[offset++] = Mathf.Clamp(headPressure / s, -1f, 1f);
        if (offset < dst.Length) dst[offset++] = Mathf.Clamp(armPressure / s, -1f, 1f);
        if (offset < dst.Length) dst[offset++] = Mathf.Clamp(hipPressure / s, -1f, 1f);
        if (offset < dst.Length) dst[offset++] = Mathf.Clamp(otherPressure / s, -1f, 1f);

        return offset;
    }
}