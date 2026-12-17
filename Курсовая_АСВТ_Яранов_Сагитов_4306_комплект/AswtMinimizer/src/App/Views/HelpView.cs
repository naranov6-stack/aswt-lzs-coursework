using System.Text;

namespace Aswt.App.Views;

public class HelpView : UserControl
{
    private readonly Panel _scroll = new();
    private readonly Label _about = new();
    private readonly Label _rules = new();
    private readonly Label _keys = new();
    private readonly Label _tech = new();

    public HelpView(IAppHost host)
    {
        BackColor = Theme.Bg;
        DoubleBuffered = true;

        _scroll.Dock = DockStyle.Fill;
        _scroll.AutoScroll = true;
        _scroll.BackColor = Theme.Bg;
        Controls.Add(_scroll);

        _about.AutoSize = true;
        _about.Font = Theme.Ui(10f);
        _about.ForeColor = Theme.Text;
        _about.Text =
            "Минимизатор ДНФ — учебная программа для поиска минимального покрытия\n" +
            "импликантной матрицы. Курсовая работа по дисциплине «Аппаратные средства\n" +
            "вычислительной техники», КНИТУ-КАИ им. А.Н. Туполева-КАИ, 2026 г.\n\n" +
            "Авторы: Яранов Н.С., Сагитов И.И., группа 4306.\n" +
            "Научный руководитель: доцент кафедры компьютерных систем, к.т.н. Гибадуллин Р.Ф.";

        _rules.AutoSize = true;
        _rules.Font = Theme.Ui(9.5f);
        _rules.ForeColor = Theme.Muted;
        _rules.MaximumSize = new Size(1000, 0);
        _rules.Text =
            "1. Задайте число переменных (2…8) и отметьте единичные наборы функции.\n" +
            "2. Выберите режим: «Среда ЛЗС» — покрытие по правилам среды (микросекунды),\n" +
            "   «Минимальное покрытие» — минимальная ДНФ с гарантией оптимальности.\n" +
            "3. Нажмите «Минимизировать» (F5). Программа построит сокращённую ДНФ\n" +
            "   методом Квайна — Мак-Класки и импликантную матрицу.\n" +
            "4. На вкладке «Решение» сравните покрытие, выбранное в ЛЗС,\n" +
            "   и минимальное покрытие с ветвлением и границами.\n" +
            "5. Кнопка «▶» проигрывает шаги среды на матрице:\n" +
            "   подсвечивается выбранный столбец и выбранная строка.\n" +
            "6. В разделе «Эксперимент» измеряется время работы алгоритмов\n" +
            "   и доля случаев, когда среда не даёт минимальное покрытие. Шкала показывает\n" +
            "   прогресс серии, кнопка «Отмена» прерывает расчёт.\n" +
            "7. Кнопка ☀/☾ в шапке переключает тёмную и светлую тему; выбор сохраняется\n" +
            "   в settings.json рядом с программой.";

        _keys.AutoSize = true;
        _keys.Font = Theme.Ui(9.5f);
        _keys.ForeColor = Theme.Muted;
        _keys.Text =
            "F5 — выполнить минимизацию\n" +
            "Ctrl+1 — исходная функция\n" +
            "Ctrl+2 — среда ЛЗС\n" +
            "Ctrl+3 — решение\n" +
            "Ctrl+4 — эксперимент\n" +
            "Ctrl+5 — справка";

        _tech.AutoSize = true;
        _tech.Font = Theme.Ui(9.5f);
        _tech.ForeColor = Theme.Dim;
        _tech.MaximumSize = new Size(1000, 0);
        _tech.Text =
            "Технологии: C# 12, .NET 8, Windows Forms. Все вычисления выполняются\n" +
            "в битовых масках, интерфейс не блокируется во время расчёта.\n\n" +
            "Обозначения: x₁…xₙ — переменные; ¬ — отрицание; · — конъюнкция; ∨ — дизъюнкция;\n" +
            "Rᵢ — строка импликантной матрицы (простая импликанта).";

        _scroll.Controls.AddRange(new Control[] { _about, _rules, _keys, _tech });
        Resize += (_, _) => LayoutAll();
    }

    private void LayoutAll()
    {
        int pad = 28;
        _about.Location = new Point(pad, pad);
        _rules.Location = new Point(pad, _about.Bottom + 22);
        _keys.Location = new Point(pad, _rules.Bottom + 22);
        _tech.Location = new Point(pad, _keys.Bottom + 22);
        _scroll.AutoScrollMinSize = new Size(0, _tech.Bottom + 40);
    }
}
