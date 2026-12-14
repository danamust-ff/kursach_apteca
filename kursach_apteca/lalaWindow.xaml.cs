using System;
using System.Collections.Generic;
using System.Collections.ObjectModel; // Важно для ObservableCollection
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using static kursach_apteca.Medicines_Page;

namespace kursach_apteca
{
    public partial class lalaWindow : Window
    {
        // Свойства для приема данных из главного окна
        public ObservableCollection<CartItem> CartItems { get; set; }
        public SellerOption SelectedSeller { get; set; }
        private Buyers selectedBuyer;

        public lalaWindow()
        {
            InitializeComponent();
            this.Closing += lalaWindow_Closing;
            this.DataContext = this;
        }

        private void lalaWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            // Если корзина не пуста, не даем закрыть окно просто так
            if (CartItems != null && CartItems.Count > 0)
            {
                var result = MessageBox.Show("В корзине есть товары. Вы уверены, что хотите закрыть без оплаты?",
                                             "Подтверждение", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (result == MessageBoxResult.No)
                {
                    e.Cancel = true; // Отменяем закрытие
                }
            }
        }

        private void RemoveFromCart_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var item = button?.Tag as CartItem;
            if (item != null && CartItems != null)
            {
                CartItems.Remove(item);
            }
        }

        private void CartQuantity_TextChanged(object sender, TextChangedEventArgs e)
        {
            var textBox = sender as TextBox;
            var item = textBox?.DataContext as CartItem;
            int quantity;
            if (item != null && int.TryParse(textBox.Text, out quantity))
            {
                item.Quantity = quantity < 1 ? 1 : quantity;
            }
        }

        private void TBCustomerPhone_TextChanged(object sender, TextChangedEventArgs e)
        {
            var phone = (TBCustomerPhone.Text ?? string.Empty).Trim();
            selectedBuyer = PharmacyEntities.GetContext().Buyers
                .ToList()
                .FirstOrDefault(b => NormalizePhone(b.Phone) == NormalizePhone(phone));

            CustomerStatus.Text = selectedBuyer == null
                ? (string.IsNullOrWhiteSpace(phone) ? "Введите телефон клиента" : "Клиент не найден — сначала добавьте его")
                : "Клиент добавлен: " + GetFullName(selectedBuyer);
        }

        private void Pay_Click(object sender, RoutedEventArgs e)
        {
            if (CartItems == null || CartItems.Count == 0)
            {
                MessageBox.Show("Добавьте хотя бы один товар в чек.", "Оплата", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var hasCustomerPhone = !string.IsNullOrWhiteSpace(TBCustomerPhone.Text);
            if (hasCustomerPhone && selectedBuyer == null)
            {
                MessageBox.Show("Укажите телефон существующего клиента.", "Оплата", MessageBoxButton.OK, MessageBoxImage.Warning);
                TBCustomerPhone.Focus();
                return;
            }

            if (SelectedSeller == null)
            {
                MessageBox.Show("Продавец не выбран. Закройте окно и выберите продавца на главной странице.", "Оплата", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            foreach (var item in CartItems)
            {
                if (item.Quantity < 1 || item.Quantity > item.Drug.Stock)
                {
                    MessageBox.Show("Проверьте количество товара «" + item.Drug.Name + "» и остаток на складе.", "Оплата", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (item.Drug.IsPrescription &&
                    (string.IsNullOrWhiteSpace(item.DoctorName) ||
                     !item.IssueDate.HasValue ||
                     item.IssueDate.Value.Date > DateTime.Today))
                {
                    if (item.IssueDate.HasValue && item.IssueDate.Value.Date > DateTime.Today)
                    {
                        MessageBox.Show("Дата выдачи рецепта не может быть будущей.", "Оплата", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                    else
                    {
                        MessageBox.Show("Для рецептурного товара \"" + item.Drug.Name + "\" укажите ФИО врача и дату выдачи рецепта.", "Оплата", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                    return;
                }

                if (item.Drug.IsPrescription && selectedBuyer == null)
                {
                    MessageBox.Show("Для рецептурного товара необходимо указать телефон клиента.", "Оплата", MessageBoxButton.OK, MessageBoxImage.Warning);
                    TBCustomerPhone.Focus();
                    return;
                }
            }

            var context = PharmacyEntities.GetContext();
            try
            {
                using (var transaction = context.Database.BeginTransaction())
                {
                    foreach (var item in CartItems)
                    {
                        Recipes recipe = null;
                        if (item.Drug.IsPrescription)
                        {
                            recipe = new Recipes
                            {
                                BuyerID = selectedBuyer.BuyerID,
                                IssueDate = item.IssueDate.Value,
                                DoctorName = item.DoctorName,
                                Diagnosis = "Дата выдачи рецепта: " + item.IssueDate.Value.ToString("dd.MM.yyyy"),
                                DrugID = item.Drug.DrugID
                            };
                            context.Recipes.Add(recipe);
                        }

                        item.Drug.Stock -= item.Quantity;
                        context.Sales.Add(new Sales
                        {
                            SaleDate = DateTime.Today,
                            Quantity = item.Quantity,
                            DrugID = item.Drug.DrugID,
                            BuyerID = selectedBuyer == null ? (int?)null : selectedBuyer.BuyerID,
                            SellerID = SelectedSeller.SellerID, // Используем переданного продавца
                            Recipes = recipe,
                            ByPrescription = item.Drug.IsPrescription
                        });
                    }

                    context.SaveChanges();
                    transaction.Commit();
                }

                CartItems.Clear();
                MessageBox.Show("Продажа успешно оформлена.", "Оплата", MessageBoxButton.OK, MessageBoxImage.Information);
                this.Close(); // Закрываем окно корзины после успешной оплаты
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось оформить продажу:\n" + ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static string NormalizePhone(string phone)
        {
            return new string((phone ?? string.Empty).Where(char.IsDigit).ToArray()).TrimStart('7').TrimStart('8');
        }

        private static string GetFullName(Buyers buyer)
        {
            return string.Join(" ", new[] { buyer.LastName, buyer.FirstName, buyer.Patronymic }.Where(value => !string.IsNullOrWhiteSpace(value)));
        }
    }
}