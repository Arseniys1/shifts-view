using System.Windows.Forms;

namespace ShiftsView.UI
{
    /// <summary>
    /// Таблица только для чтения: клики по ячейкам и заголовкам не выделяют
    /// строки/столбцы, чтобы выделение не путалось с подсветкой сегодняшнего дня.
    /// </summary>
    public sealed class ReadOnlyGridView : DataGridView
    {
        public ReadOnlyGridView()
        {
            TabStop = false;
        }

        protected override bool ShowFocusCues
        {
            get { return false; }
        }

        protected override void OnCellMouseDown(DataGridViewCellMouseEventArgs e)
        {
            // Намеренно не вызываем base: он выделяет ячейку/строку.
        }

        protected override void OnCellMouseUp(DataGridViewCellMouseEventArgs e)
        {
        }

        protected override void OnCellClick(DataGridViewCellEventArgs e)
        {
        }

        protected override void OnColumnHeaderMouseClick(DataGridViewCellMouseEventArgs e)
        {
        }
    }
}
