import { Component, Input, Output, EventEmitter, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Product, ProductService, Category, CategoryService, StaticValue, StaticValueService } from '../../../services/management/management.service';
import { environment } from '../../../../../environments/environment';
import { CatagoryDynamicComponent } from '../CatagoryDynamic/catagory-dynamic.component';

@Component({
  selector: 'app-product-list-popup',
  standalone: true,
  imports: [CommonModule, FormsModule, CatagoryDynamicComponent],
  templateUrl: './product-list-popup.component.html',
  styleUrls: ['./product-list-popup.component.css']
})
export class ProductListPopupComponent implements OnInit {

  @Input() companyId!: number;
  @Input() productListStyle: 'table' | 'list' | 'scroll' = 'table';
  @Input() keyWord: string = '';
  @Input() displayMode: 'popup' | 'flat' = 'popup';
  @Input() preSelectedItems: any[] = [];

  @Output() close = new EventEmitter<void>();
  @Output() productSelected = new EventEmitter<any[]>(); // Emits an Array of Order Items

  products: any[] = [];
  filteredProducts: any[] = [];
  categories: Category[] = [];
  expandedCategories = new Set<number>();
  selectedCategoryId: number | null = null;
  loading = true;

  selectedItemsMap = new Map<number, any>();

  searchFilters = {
    name: '',
    brand: '',
    category: '',
    status: ''
  };

  // Custom Request Form State
  showCustomRequest = false;
  brands: StaticValue[] = [];
  manufactures: StaticValue[] = [];
  units: StaticValue[] = [];
  customProduct = {
    name: '',
    quantity: 1,
    unit: '',
    description: '',
    categoryId: 0,
    brandId: 0,
    manufacturerId: 0
  };
  customProductImage: File | null = null;
  customProductImagePreview: string | null = null;
  submittingCustom = false;

  constructor(
    private productService: ProductService,
    private categoryService: CategoryService,
    private staticValueService: StaticValueService
  ) { }

  ngOnInit(): void {
    // 1. Populate Memory Map with pre-selected items passed from Parent
    if (this.preSelectedItems && this.preSelectedItems.length > 0) {
      this.preSelectedItems.forEach(item => {
        this.selectedItemsMap.set(item.productId, item);
      });
    }

    this.loadCategories();
    this.loadBrandsAndManufactures();

    if (this.companyId) {
      this.loadProducts();
    } else {
      this.loading = false;
    }
  }

  loadCategories(): void {
    this.categoryService.getCategories().subscribe({
      next: (cats) => {
        this.categories = cats;
      },
      error: (err) => {
        console.error('Error loading categories', err);
      }
    });
  }

  loadProducts(): void {
    this.loading = true;

    this.productService.SearchProducts(this.keyWord || '').subscribe({
      next: (response: any) => {
        const result = response?.result?.data || response?.data || (Array.isArray(response?.result) ? response.result : Array.isArray(response) ? response : []);

        this.products = result
          .filter((p: Product) => (p.status || '').toString().trim().toUpperCase() !== 'REJECTED')
          .map((p: Product) => ({
            ...p,
            imageUrl: this.getImageUrl((p as any).defaultImage),
            unit: (p as any).unit || '',

            // 2. Automatically check the box if it exists in our Memory Map!
            selected: this.selectedItemsMap.has(p.id)
          }));

        this.applyFilters();
      },
      error: err => {
        console.error('Error loading products', err);
      },
      complete: () => {
        this.loading = false;
      }
    });
  }

  applyFilters(): void {
    this.filteredProducts = this.products.filter(p => {
      const nameMatch = !this.searchFilters.name || p.name?.toLowerCase().includes(this.searchFilters.name.toLowerCase());
      const brandMatch = !this.searchFilters.brand || this.getBrandName(p.brandId)?.toLowerCase().includes(this.searchFilters.brand.toLowerCase());
      
      // Category match: either selectedCategoryId is null, or matches exactly, or matches subcategories
      let categoryMatch = true;
      if (this.selectedCategoryId) {
        categoryMatch = p.categoryId === this.selectedCategoryId || this.isSubcategoryOf(p.categoryId, this.selectedCategoryId);
      }

      const statusMatch = !this.searchFilters.status || p.status?.toLowerCase().includes(this.searchFilters.status.toLowerCase());
      return nameMatch && brandMatch && categoryMatch && statusMatch;
    });
  }

  isSubcategoryOf(prodCatId: number, selectedId: number): boolean {
    const findAndCheck = (cats: Category[]): boolean => {
      for (const cat of cats) {
        if (cat.id === selectedId) {
          return cat.children?.some(c => c.id === prodCatId || (c.children && this.isSubcategoryOf(prodCatId, c.id))) || false;
        }
        if (cat.children && cat.children.length > 0) {
          if (findAndCheck(cat.children)) return true;
        }
      }
      return false;
    };
    return findAndCheck(this.categories);
  }

  selectCategory(catId: number | null): void {
    this.selectedCategoryId = catId;
    this.applyFilters();
  }

  toggleCategoryExpand(catId: number, event: MouseEvent): void {
    event.stopPropagation();
    if (this.expandedCategories.has(catId)) {
      this.expandedCategories.delete(catId);
    } else {
      this.expandedCategories.add(catId);
    }
  }

  isCategoryExpanded(catId: number): boolean {
    return this.expandedCategories.has(catId);
  }

  isProductApproved(p: any): boolean {
    const status = (p?.status || '').toString().trim().toUpperCase();
    const approveFg = (p?.approveFg ?? p?.approve_fg ?? '').toString().trim().toUpperCase();
    return status === 'APPROVED' || approveFg === '1' || approveFg === 'Y';
  }

  // ===============================
  // TOGGLE MULTI-SELECTION
  // ===============================
  toggleSelection(product: any): void {
    if (!this.isProductApproved(product)) {
      return;
    }
    product.selected = !product.selected;

    if (product.selected) {
      // Create the exact JSON format expected by the Order Service
      const orderItemFormat = {
        productId: product.id,
        productName: product.name,
        quantity: 1,
        unit: product.unit || 'pcs',
        unit_rate: product.price || product.rate || 0,
        total_amount: product.price || product.rate || 0,
        remarks: '',
        isCustom: (product.status || '').toLowerCase() !== 'approved'
      };

      // Save to map
      this.selectedItemsMap.set(product.id, orderItemFormat);
    } else {
      // Remove from map if user unchecks the box
      this.selectedItemsMap.delete(product.id);
    }
  }

  // ===============================
  // CONFIRM AND EMIT ARRAY
  // ===============================
  confirmSelection(): void {
    // Extract everything currently in the map into a clean array
    const allSelectedArray = Array.from(this.selectedItemsMap.values());

    // Emit array of items back to parent
    this.productSelected.emit(allSelectedArray);

    if (this.displayMode === 'popup') {
      this.closePopup();
    }
  }

  // ===============================
  // CUSTOM PRODUCT REQUEST FLOW
  // ===============================
  async loadBrandsAndManufactures(): Promise<void> {
    try {
      const catalogs = await this.staticValueService.getStaticValuesCatagory().toPromise();
      const brandCatalog = catalogs?.find((c: any) => c.catalogName === 'Brand');
      if (brandCatalog) {
        const rawBrands = (await this.staticValueService.getStaticValues(brandCatalog.catalogId).toPromise()) || [];
        this.brands = rawBrands.filter((x: any) => ((x.approveFg ?? x.ApproveFg ?? '') + '').toUpperCase() === 'Y');
      }
      const manufactureCatalog = catalogs?.find((c: any) => c.catalogName === 'Manufacture');
      if (manufactureCatalog) {
        const rawManufactures = (await this.staticValueService.getStaticValues(manufactureCatalog.catalogId).toPromise()) || [];
        this.manufactures = rawManufactures.filter((x: any) => ((x.approveFg ?? x.ApproveFg ?? '') + '').toUpperCase() === 'Y');
      }
      const unitCatalog = catalogs?.find((c: any) => (c.catalogName || '').toLowerCase() === 'units');
      if (unitCatalog) {
        this.units = (await this.staticValueService.getStaticValues(unitCatalog.catalogId).toPromise()) || [];
        if (this.units.length > 0 && !this.customProduct.unit) {
          this.customProduct.unit = this.units[0].staticValueKey;
        }
      }
    } catch (err) {
      console.error('Error loading brands/manufacturers', err);
    }
  }

  onCustomCategoryChosen(catId: number) {
    this.customProduct.categoryId = catId || 0;
  }

  openCustomRequestForm() {
    this.showCustomRequest = true;
    this.resetCustomProductForm();
  }

  closeCustomRequestForm() {
    this.showCustomRequest = false;
  }

  onFileSelected(event: any) {
    const file = event.target.files?.[0];
    if (file) {
      this.customProductImage = file;
      const reader = new FileReader();
      reader.onload = () => {
        this.customProductImagePreview = reader.result as string;
      };
      reader.readAsDataURL(file);
    }
  }

  removeSelectedFile() {
    this.customProductImage = null;
    this.customProductImagePreview = null;
  }

  addCustomRequest() {
    if (!this.customProduct.name || this.customProduct.name.trim() === '') {
      alert('Product name is required.');
      return;
    }
    if (!this.customProduct.categoryId) {
      alert('Please select a category.');
      return;
    }
    if (!this.customProduct.brandId) {
      alert('Please select a brand.');
      return;
    }
    if (!this.customProduct.manufacturerId) {
      alert('Please select a manufacturer.');
      return;
    }

    this.submittingCustom = true;

    // Create a new product payload matching what AddProduct expects
    const newProductPayload: Product = {
      id: 0,
      name: this.customProduct.name.trim(),
      description: this.customProduct.description || 'Custom request item',
      defaultImage: '',
      categoryId: Number(this.customProduct.categoryId),
      brandId: Number(this.customProduct.brandId),
      manufacturerId: Number(this.customProduct.manufacturerId),
      unit: this.customProduct.unit || 'pcs',
      rate: 0, // Custom items don't have catalog prices
      hsCode: '',
      status: 'Pending',
      categoryName: '',
      categorySlug: '',
      seoTitle: this.customProduct.name.trim(),
      seoDescription: this.customProduct.description || 'Custom request item',
      activeFlag: true,
      createdBy: ''
    };

    const images = this.customProductImage 
      ? [{ file: this.customProductImage, isDefault: true }] 
      : [];

    this.productService.createProduct(newProductPayload, images).subscribe({
      next: (createdProduct: any) => {
        const createdId = createdProduct?.id || createdProduct?.result?.id;
        const createdName = createdProduct?.name || createdProduct?.result?.name || this.customProduct.name;

        // Map the created product to the cart item format
        const orderItemFormat = {
          productId: createdId,
          productName: createdName,
          quantity: this.customProduct.quantity,
          unit_rate: 0,
          total_amount: 0,
          remarks: this.customProduct.description,
          unit: this.customProduct.unit,
          isCustom: true  // Flag so parent form sets status = 'pending'
        };

        // Add to selected map
        this.selectedItemsMap.set(createdId, orderItemFormat);

        // Immediately add to local products list so it is visible even while reloading
        const createdItem = {
          ...(createdProduct?.result || createdProduct),
          id: createdId,
          name: createdName,
          categoryId: newProductPayload.categoryId,
          brandId: newProductPayload.brandId,
          manufacturerId: newProductPayload.manufacturerId,
          unit: this.customProduct.unit,
          status: 'Pending',
          selected: true,
          imageUrl: ''
        };
        if (!this.products.some(p => p.id === createdId)) {
          this.products = [createdItem, ...this.products];
          this.applyFilters();
        }

        // Reset and close
        this.showCustomRequest = false;
        this.submittingCustom = false;
        this.resetCustomProductForm();

        // Reload products list so the custom product is indexed from backend
        this.loadProducts();
      },
      error: (err) => {
        console.error('Error adding custom product:', err);
        const msg = err?.error?.error || err?.error?.message || 'Failed to add custom product. Please try again.';
        alert(msg);
        this.submittingCustom = false;
      }
    });
  }

  resetCustomProductForm() {
    this.customProduct = {
      name: '',
      quantity: 1,
      unit: this.units.length > 0 ? this.units[0].staticValueKey : 'pcs',
      description: '',
      categoryId: 0,
      brandId: 0,
      manufacturerId: 0
    };
    this.customProductImage = null;
    this.customProductImagePreview = null;
    this.submittingCustom = false;
  }

  // ===============================
  // HELPERS
  // ===============================
  getImageUrl(imageName?: string): string {
    return imageName
      ? `${environment.apiBaseUrl}/api/CompanyFile?fileName=${encodeURIComponent(imageName)}`
      : 'assets/images/no-image.png';
  }

  getCategoryName(categoryId: number, fallbackName?: string): string {
    const findPath = (cats: Category[], trail: string[] = []): string[] | null => {
      for (const cat of cats) {
        const nextTrail = [...trail, cat.name];
        if (cat.id === categoryId) return nextTrail;
        if (cat.children && cat.children.length > 0) {
          const found = findPath(cat.children, nextTrail);
          if (found) return found;
        }
      }
      return null;
    };
    const path = findPath(this.categories);
    if (path && path.length > 0) return path.join(' > ');
    return fallbackName || ('Category ' + categoryId);
  }

  getBrandName(brandId: number): string {
    return 'Brand ' + brandId;
  }

  closePopup(): void {
    this.close.emit();
  }
}
