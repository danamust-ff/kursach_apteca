using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Data.Entity;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace kursach_apteca
{
    public partial class Medicines_Page : Page
    {
        public ObservableCollection<CartItem> CartItems { get; } = new ObservableCollection<CartItem>();
        private bool _isInitialized = false;
        private lalaWindow _cartWindow;

        private Sellers _currentSeller;
        


        public Medicines_Page(Sellers seller)
        {
            InitializeComponent();
             _currentSeller = seller; 
            LoadSellers();
            var currentDrugs = PharmacyEntities.GetContext().Drugs.ToList();
            MedicinesListView.ItemsSource = currentDrugs;
            ComboType.SelectedIndex = 0;
            UpdateDrugs();
            this.Loaded += Medicines_Page_Loaded;

            FIOTB.Text = $"{seller.LastName} {seller.FirstName} ";

            if (seller.Role == 2) RoleTB.Text = "Кассир-администратор";
            else
            {
                RoleTB.Text = "Кассир";
                BtnDrudsAdd.Visibility = Visibility.Collapsed;
            }
        }

        private void Medicines_Page_Loaded(object sender, RoutedEventArgs e)
        {
            UpdateDrugs();
            ComboType.SelectedIndex = 0;
        }

        private void UpdateDrugs()
        {
            if (ComboType == null || TBSearch == null || MedicinesListView == null) return;

            var currentDrugs = PharmacyEntities.GetContext().Drugs.ToList();

            if (ComboType.SelectedIndex == 1) currentDrugs = currentDrugs.Where(p => p.Categoty == "Лекарство").ToList();
            else if (ComboType.SelectedIndex == 2) currentDrugs = currentDrugs.Where(p => p.Categoty == "БАД").ToList();
            else if (ComboType.SelectedIndex == 3) currentDrugs = currentDrugs.Where(p => p.Categoty == "Косметика и уход").ToList();

            currentDrugs = currentDrugs.Where(p => p.Name.ToLower().Contains(TBSearch.Text.ToLower()) || p.ViewN.ToLower().Contains(TBSearch.Text.ToLower())).ToList();
            MedicinesListView.ItemsSource = currentDrugs;
        }

        private void MedicinesListView_SelectionChanged(object sender, SelectionChangedEventArgs e) { }

        private void MedicinesListView_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var source = e.OriginalSource as DependencyObject;
            if (FindVisualParent<Button>(source) != null) return;

            var listViewItem = FindVisualParent<ListViewItem>(source);
            var selectedDrug = listViewItem?.Content as Drugs;
            if (selectedDrug != null && NavigationService != null)
            {
                e.Handled = true;
                NavigationService.Navigate(new DrugDetailsPage(selectedDrug));
            }
        }

        private static T FindVisualParent<T>(DependencyObject child) where T : DependencyObject
        {
            while (child != null)
            {
                var parent = child as T;
                if (parent != null) return parent;

                if (child is Visual || child is System.Windows.Media.Media3D.Visual3D)
                    child = VisualTreeHelper.GetParent(child);
                else if (child is FrameworkContentElement frameworkContentElement)
                    child = frameworkContentElement.Parent;
                else if (child is ContentElement contentElement)
                    child = ContentOperations.GetParent(contentElement);
                else
                    child = null;
            }
            return null;
        }

        private void LoadSellers()
        {
            var sellers = PharmacyEntities.GetContext().Sellers
                .ToList()
                .Select(s => new SellerOption { SellerID = s.SellerID, FullName = GetFullName(s) })
                .ToList();

            //CBSeller.ItemsSource = sellers;
            //if (sellers.Count == 1) CBSeller.SelectedIndex = 0;
        }

        private void AddToCart_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var drug = button?.DataContext as Drugs;
            if (drug == null) return;

            var item = CartItems.FirstOrDefault(i => i.Drug.DrugID == drug.DrugID);
            if (item == null) CartItems.Add(new CartItem { Drug = drug, Quantity = 1 });
            else if (item.Quantity < drug.Stock) item.Quantity++;
            else
            {
                MessageBox.Show("Нельзя добавить больше товара, чем есть на складе.", "Корзина", MessageBoxButton.OK, MessageBoxImage.Warning);
                return; // Выходим, если превышен лимит
            }

            // Открываем корзину (или активируем уже открытую)
            OpenCartWindow();
        }

        private void BtnOpenCart_Click(object sender, RoutedEventArgs e)
        {
            OpenCartWindow();
        }

        // Вспомогательный метод для открытия/обновления корзины
        private void OpenCartWindow()
        {
            // Если окно уже открыто, просто активируем его
            if (_cartWindow != null && _cartWindow.IsVisible)
            {
                _cartWindow.Activate();
                return;
            }

            // 1. Создаем новое окно
            _cartWindow = new lalaWindow();

            // 2. Передаем данные ДО открытия
            _cartWindow.CartItems = this.CartItems;
            _cartWindow.SelectedSeller = new SellerOption
            {
                SellerID = _currentSeller.SellerID,
                FullName = GetFullName(_currentSeller)
            };

            // 3. Очищаем ссылку, когда окно закроется
            _cartWindow.Closed += (s, args) => _cartWindow = null;

            // 4. Открываем окно (ОДИН РАЗ!)
            _cartWindow.ShowDialog();

            // 5. После закрытия обновляем список товаров
            UpdateDrugs();
        }


        // Кнопка открытия корзины (добавьте её в XAML)


        private static string NormalizePhone(string phone)
        {
            return new string((phone ?? string.Empty).Where(char.IsDigit).ToArray()).TrimStart('7').TrimStart('8');
        }

        private static string GetFullName(Buyers buyer)
        {
            return string.Join(" ", new[] { buyer.LastName, buyer.FirstName, buyer.Patronymic }.Where(value => !string.IsNullOrWhiteSpace(value)));
        }

        private static string GetFullName(Sellers seller)
        {
            return string.Join(" ", new[] { seller.LastName, seller.FirstName, seller.Patronymic }.Where(value => !string.IsNullOrWhiteSpace(value)));
        }

        private void TBSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            SearchPlaceholder.Visibility = string.IsNullOrEmpty(TBSearch.Text) ? Visibility.Visible : Visibility.Collapsed;
            UpdateDrugs();
        }

        private void ComboType_SelectionChanged_1(object sender, SelectionChangedEventArgs e)
        {
            UpdateDrugs();
        }

        private void BtnSales_Click(object sender, RoutedEventArgs e) => NavigationService?.Navigate(new SalesDrug());
        private void BtnExpiry_Click(object sender, RoutedEventArgs e) => NavigationService?.Navigate(new BestBeforDatePage());
        private void BtnDrudsAdd_Click(object sender, RoutedEventArgs e) => NavigationService?.Navigate(new AddNewDrugPage());
        private void BtnNewBuyers_Click(object sender, RoutedEventArgs e) => NavigationService?.Navigate(new AddNewBuyersPage());

        public class CartItem
        {
            public Drugs Drug { get; set; }
            public int Quantity { get; set; }
            public string DoctorName { get; set; }
            public string Diagnosis { get; set; }
            public DateTime? IssueDate { get; set; }
        }

        public class SellerOption
        {
            public int SellerID { get; set; }
            public string FullName { get; set; }
        }
    }
}