import {
  Component,
  OnInit,
  ChangeDetectorRef,
  ViewChild,
  ElementRef,
  Input,
  Output,
  EventEmitter
} from '@angular/core';

import { CommonModule } from '@angular/common';
import {
  FormBuilder,
  FormGroup,
  Validators,
  ReactiveFormsModule,
  FormControl
} from '@angular/forms';

import { ActivatedRoute, Router } from '@angular/router';

import {
  Product,
  ProductService,
  StaticValueCatalog,
  StaticValue,
  StaticValueService,
  CategoryService,
  Category
} from '../../../../services/management/management.service';

import { environment } from '../../../../../../environments/environment';
import { CatagoryDynamicComponent } from '../../../CustomComponents/CatagoryDynamic/catagory-dynamic.component';
import { CategoryDynamicMultiComponent } from '../../../CustomComponents/CatagoryDynamicMulti/catagory-dynamic-multi.component';
import { CompanyService } from '../../../../services/management/company.service';
import { AuthService } from '../../../../services/auth.service';
import Swal from 'sweetalert2';


@Component({
  selector: 'app-product-form',
  standalone: true,
  imports: [
    CommonModule,
    ReactiveFormsModule,
    CatagoryDynamicComponent,
    CategoryDynamicMultiComponent
  ],
  templateUrl: './product-form.component.html',
})
export class ProductFormComponent implements OnInit {

  @Input() productId?: number;
  @Input() isModal: boolean = false;
  editMode: boolean = false;

  @Output() closeModal = new EventEmitter<void>();
  @Output() productSaved = new EventEmitter<void>();

  @ViewChild('fileInput', { static: false })
  fileInput!: ElementRef<HTMLInputElement>;

  form!: FormGroup;

  loading = false;
  error: string | null = null;

  snackbar = {
    show: false,
    message: '',
    success: true
  };

  /* -------------------- CATEGORY -------------------- */

  treeCategories: Category[] = [];
  flatCategories: Category[] = [];

  categoryControl = new FormControl('');
  selectedCategoryId?: number;


  /* -------------------- BRAND -------------------- */

  brandControl = new FormControl('');
  brands: StaticValue[] = [];
  filteredBrands: StaticValue[] = [];
  showBrandMenu = false;
  brandCatalogId: number | null = null;
  showAddBrand = false;
  newBrandControl = new FormControl('');
  addingBrand = false;


  /* -------------------- MANUFACTURE -------------------- */

  manufactureControl = new FormControl('');
  manufactures: StaticValue[] = [];
  filteredManufacture: StaticValue[] = [];
  showManufactureMenu = false;
  manufactureCatalogId: number | null = null;
  showAddManufacture = false;
  newManufactureControl = new FormControl('');
  addingManufacture = false;


  /* -------------------- UNIT -------------------- */
  units: StaticValue[] = [];
  unitCatalogId: number | null = null;
  showAddUnit = false;
  newUnitControl = new FormControl('');
  addingUnit = false;

  /* -------------------- IMAGES -------------------- */

  productImages: {
    id?: number;
    file?: File | null;
    previewUrl: string;
    isDefault: boolean
  }[] = [];

  deletedImageIds: number[] = [];

  isAdmin: boolean = false;
  currentCompanyId: number | null = null;
  productCompanyId: number | null = null;
  productCompanyName: string = '';
  productCompanyAssignedCategoryIds: number[] = [];
  companyCategoriesLoaded: boolean = false;
  initialProductCategoryId?: number;
  previousCategoryId?: number;
  private isHandlingCategoryCheck = false;

  // Category Assign Modal (when admin changes category to one the creator company doesn't have right to)
  showCategoryAssignModal = false;
  assignInitialCategoryIds: number[] = [];
  assignSelectedCategoryIds: number[] = [];
  assignPendingCategoryId: number = 0;
  savingCompanyCategories = false;
  approveOnUpdate = false;


  constructor(
    private fb: FormBuilder,
    private productService: ProductService,
    private router: Router,
    private service: StaticValueService,
    private categoryService: CategoryService,
    private companyService: CompanyService,
    private authService: AuthService,
    private cdr: ChangeDetectorRef,
    private route: ActivatedRoute
  ) {

    this.form = this.fb.group({
      name: ['', Validators.required],
      description: ['', Validators.required],
      categoryId: ['', [Validators.required, Validators.min(1)]],
      brandId: ['', Validators.required],
      manufacturerId: ['', Validators.required],
      unit: ['', Validators.required],
      rate: [0, [Validators.required, Validators.min(0)]],
      hsCode: [''],
      activeFlag: [true]
    });

    this.checkUserRole();
    if (!this.isAdmin) {
      this.form.get('rate')?.clearValidators();
      this.form.get('rate')?.updateValueAndValidity();
    }

  }


  /* =========================================================
     INIT
  ========================================================= */

  ngOnInit(): void {

    this.route.paramMap.subscribe(params => {

      const nav = this.router.getCurrentNavigation();
      const snackbar = nav?.extras?.state?.['snackbar'];

      const routeId = params.get('id');

      // Only use route params if not passed as Input (for modal use)
      if (!this.productId && routeId) {
        this.productId = +routeId;
        this.editMode = true;
      }

      this.editMode = !!this.productId;

      if (snackbar) {
        this.snackbar = {
          show: true,
          message: snackbar.message,
          success: snackbar.success
        };

        setTimeout(() => {
          this.snackbar.show = false;
        }, 3000);
      }


      /* -------- BRAND SEARCH -------- */

      this.brandControl.valueChanges.subscribe(value => {
        this.filteredBrands = this.filterItems(this.brands, value || '');
        this.showBrandMenu = true;
      });


      /* -------- MANUFACTURE SEARCH -------- */

      this.manufactureControl.valueChanges.subscribe(value => {
        this.filteredManufacture = this.filterItems(this.manufactures, value || '');
        this.showManufactureMenu = true;
      });


      /* -------- LOAD DATA -------- */

      Promise.all([
        this.getAllCatalogs(),
        this.loadCategoryTree()
      ]).then(() => {

        if (this.editMode && this.productId) {
          this.loadProductForEdit(this.productId);
        }

      });

    });

  }


  /* =========================================================
     FILTER
  ========================================================= */

  filterItems(list: StaticValue[], search: string): StaticValue[] {
    const value = (search || '').toLowerCase();

    return list.filter(i =>
      i.staticValueKey.toLowerCase().includes(value)
    );
  }


  /* =========================================================
     STATIC VALUES
  ========================================================= */

  async getAllCatalogs() {

    this.loading = true;

    try {

      const catalogs: StaticValueCatalog[] | undefined =
        await this.service.getStaticValuesCatagory().toPromise();


      /* -------- BRAND -------- */

      const brandCatalog = catalogs?.find(
        c => c.catalogName === 'Brand'
      );

      if (brandCatalog) {
        this.brandCatalogId = brandCatalog.catalogId;
        const data =
          await this.service.getStaticValues(brandCatalog.catalogId).toPromise();

        this.brands = data || [];
        this.filteredBrands = [...this.brands];

      }


      /* -------- MANUFACTURE -------- */

      const manufactureCatalog = catalogs?.find(
        c => c.catalogName === 'Manufacture'
      );

      if (manufactureCatalog) {
        this.manufactureCatalogId = manufactureCatalog.catalogId;
        const data =
          await this.service.getStaticValues(manufactureCatalog.catalogId).toPromise();

        this.manufactures = data || [];
        this.filteredManufacture = [...this.manufactures];

      }

      /* -------- UNIT -------- */
      const unitCatalog = catalogs?.find(
        c => c.catalogName === 'units'
      );
      if (unitCatalog) {
        this.unitCatalogId = unitCatalog.catalogId;
        const data =
          await this.service.getStaticValues(unitCatalog.catalogId).toPromise();
        this.units = data || [];
      }

    }
    catch (err) {

      this.error = 'Failed to load catalogs';
      console.error(err);

    }
    finally {

      this.loading = false;

    }

  }


  /* =========================================================
     CATEGORY TREE
  ========================================================= */

  loadCategoryTree(): Promise<void> {

    return new Promise(resolve => {

      this.categoryService.getTreeCategories().subscribe({

        next: (tree: Category[]) => {

          this.treeCategories = tree;
          this.flatCategories = this.flattenCategories(tree);

          this.cdr.markForCheck();
          resolve();

        },

        error: err => {

          console.error('Error loading categories', err);
          this.cdr.markForCheck();
          resolve();

        }

      });

    });

  }


  flattenCategories(
    categories: Category[],
    depth: number = 1
  ): Category[] {

    let result: Category[] = [];

    for (const cat of categories) {

      result.push({ ...cat, depth });

      if (cat.children) {
        result = result.concat(
          this.flattenCategories(cat.children, depth + 1)
        );
      }

    }

    return result;

  }

  checkUserRole() {
    this.currentCompanyId = this.authService.getCompanyId();
    this.isAdmin = this.authService.isSuperAdmin();
    const claimsStr = sessionStorage.getItem('userClaims');
    if (claimsStr) {
      try {
        const claims = JSON.parse(claimsStr);
        const roleKey = 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role';
        const role = claims[roleKey];
        if (role === 'sadmin') this.isAdmin = true;
      } catch (e) {
        console.error('Error parsing user claims', e);
      }
    }
  }

  /* =========================================================
     LOAD PRODUCT FOR EDIT
  ========================================================= */

  loadProductForEdit(id: number) {

    this.loading = true;

    this.productService.getProductById(id).subscribe({

      next: res => {

        const product: Product =
          (res as any)?.result ?? res;

        this.form.patchValue({
          ...product,
          activeFlag: product.activeFlag ?? true
        });


        /* -------- BRAND -------- */

        const brand = this.brands.find(
          b => Number(b.staticId) === Number(product.brandId)
        );

        if (brand) {

          this.brandControl.setValue(
            brand.staticValueKey || brand.staticData || '',
            { emitEvent: false }
          );

          this.form.get('brandId')?.setValue(brand.staticId);

          this.filteredBrands = [...this.brands];
          this.showBrandMenu = false;

        }


        /* -------- MANUFACTURE -------- */

        const manu = this.manufactures.find(
          m => Number(m.staticId) === Number(product.manufacturerId)
        );

        if (manu) {

          this.manufactureControl.setValue(
            manu.staticValueKey || manu.staticData || '',
            { emitEvent: false }
          );

          this.form.get('manufacturerId')?.setValue(manu.staticId);

          this.filteredManufacture = [...this.manufactures];
          this.showManufactureMenu = false;

        }


        /* -------- CATEGORY & CREATOR COMPANY -------- */

        this.productCompanyId = (product as any).companyId ?? null;
        this.productCompanyName = (product as any).companyName || 'Creating Company';

        if (product.categoryId) {
          this.selectedCategoryId = product.categoryId;
          this.initialProductCategoryId = product.categoryId;
          this.previousCategoryId = product.categoryId;
        }

        if (this.isAdmin && this.productCompanyId && this.productCompanyId !== this.currentCompanyId) {
          this.companyCategoriesLoaded = false;
          this.companyService.getAssignedCategories(this.productCompanyId).subscribe({
            next: (ids: number[]) => {
              this.productCompanyAssignedCategoryIds = (ids || []).map(Number);
              this.companyCategoriesLoaded = true;
            },
            error: () => {
              this.productCompanyAssignedCategoryIds = [];
              this.companyCategoriesLoaded = true;
            }
          });
        }


        /* -------- IMAGES -------- */

        if (product?.images?.length) {

          let foundDefault = false;
          this.productImages = product.images.map(img => {
            let isDef = img.isDefault;
            if (isDef && !foundDefault) {
              foundDefault = true;
            } else if (isDef && foundDefault) {
              isDef = false; // ensure exactly 1 default across loaded images
            }
            return {
              id: img.id,
              file: null,
              previewUrl: this.getImageUrl(img.imageName),
              isDefault: isDef
            };
          });

          // Ensure exactly one is flagged if none were
          if (!foundDefault && this.productImages.length > 0) {
            this.productImages[0].isDefault = true;
          }

        }

        this.loading = false;

      },

      error: () => {

        this.error = 'Failed to load product';
        this.loading = false;

      }

    });

  }


  getImageUrl(imageName?: string): string {

    return imageName
      ? `${environment.apiBaseUrl}/api/CompanyFile?fileName=${encodeURIComponent(imageName)}`
      : 'assets/images/no-image.png';

  }


  /* =========================================================
     BRAND
  ========================================================= */

  selectBrand(brand: StaticValue) {

    this.brandControl.setValue(brand.staticValueKey);
    this.form.get('brandId')?.setValue(brand.staticId);

    this.showBrandMenu = false;
    this.filteredBrands = [];

  }


  clearBrand() {

    this.brandControl.setValue('');
    this.form.get('brandId')?.setValue(null);

  }


  /* =========================================================
     MANUFACTURE
  ========================================================= */

  selectManufacture(manu: StaticValue) {

    this.manufactureControl.setValue(manu.staticValueKey);
    this.form.get('manufacturerId')?.setValue(manu.staticId);

    this.showManufactureMenu = false;
    this.filteredManufacture = [];

  }


  clearManufacture() {

    this.manufactureControl.setValue('');
    this.form.get('manufacturerId')?.setValue(null);

  }

  saveQuickStaticValue(type: 'brand' | 'manufacture' | 'unit'): void {
    const control = type === 'brand'
      ? this.newBrandControl
      : type === 'manufacture'
        ? this.newManufactureControl
        : this.newUnitControl;
    const catalogId = type === 'brand'
      ? this.brandCatalogId
      : type === 'manufacture'
        ? this.manufactureCatalogId
        : this.unitCatalogId;

    const val = (control.value || '').trim();
    if (!val || !catalogId) return;

    if (type === 'brand') this.addingBrand = true;
    else if (type === 'manufacture') this.addingManufacture = true;
    else this.addingUnit = true;

    const payload: any = {
      catalogId,
      staticValueKey: val,
      staticData: val,
      staticDesc: val,
      approveFg: this.isAdmin ? 'Y' : 'N',
      displayOrder: 999
    };

    this.service.createStaticValue(payload).subscribe({
      next: () => {
        this.service.getStaticValues(catalogId).subscribe({
          next: (items: StaticValue[]) => {
            const list = items || [];
            const match = list.find(
              x => (x.staticValueKey || '').trim().toLowerCase() === val.toLowerCase()
            );

            if (type === 'brand') {
              this.brands = list;
              this.filteredBrands = [...list];
              if (match) this.selectBrand(match);
              this.showAddBrand = false;
              this.newBrandControl.setValue('');
              this.addingBrand = false;
            } else if (type === 'manufacture') {
              this.manufactures = list;
              this.filteredManufacture = [...list];
              if (match) this.selectManufacture(match);
              this.showAddManufacture = false;
              this.newManufactureControl.setValue('');
              this.addingManufacture = false;
            } else {
              this.units = list;
              if (match) {
                this.form.get('unit')?.setValue(match.staticValueKey);
              } else {
                this.form.get('unit')?.setValue(val);
              }
              this.showAddUnit = false;
              this.newUnitControl.setValue('');
              this.addingUnit = false;
            }
            this.cdr.markForCheck();
          },
          error: () => {
            this.addingBrand = false;
            this.addingManufacture = false;
            this.addingUnit = false;
          }
        });
      },
      error: (err: any) => {
        this.addingBrand = false;
        this.addingManufacture = false;
        this.addingUnit = false;
        Swal.fire('Error', err?.error?.message || err?.error || `Failed to add ${type}.`, 'error');
      }
    });
  }


  /* =========================================================
     CATEGORY
  ========================================================= */

  get categoryAccessWarning(): string | null {
    const normalizedId = this.selectedCategoryId ? Number(this.selectedCategoryId) : 0;
    if (
      !this.isAdmin ||
      !this.editMode ||
      !this.productCompanyId ||
      this.productCompanyId === this.currentCompanyId ||
      !this.companyCategoriesLoaded ||
      normalizedId <= 0
    ) {
      return null;
    }

    if (!this.companyHasCategoryRight(normalizedId, this.productCompanyAssignedCategoryIds)) {
      const compName = this.productCompanyName || 'this company';
      return `The ${compName} company does not have right for this category. The company who created the product cannot see this product.`;
    }
    return null;
  }

  onCategoryChosen(categoryId: number) {
    const normalizedId = categoryId && categoryId > 0 ? Number(categoryId) : 0;

    this.selectedCategoryId = normalizedId > 0 ? normalizedId : undefined;
    this.form.get('categoryId')?.setValue(normalizedId > 0 ? normalizedId : null);
    if (normalizedId > 0) {
      this.previousCategoryId = normalizedId;
    }
  }

  private companyHasCategoryRight(targetCatId: number, assignedIds: number[]): boolean {
    if (!assignedIds || assignedIds.length === 0) return false;
    const findChain = (cats: Category[], trail: number[] = []): number[] | null => {
      for (const cat of cats) {
        const nextTrail = [...trail, Number(cat.id)];
        if (Number(cat.id) === Number(targetCatId)) return nextTrail;
        if (cat.children && cat.children.length > 0) {
          const found = findChain(cat.children, nextTrail);
          if (found) return found;
        }
      }
      return null;
    };
    const chain = findChain(this.treeCategories);
    if (!chain) return assignedIds.includes(Number(targetCatId));
    return chain.some(id => assignedIds.includes(id));
  }

  getCategoryPathLabel(catId: number): string {
    if (!catId) return '';
    const findPath = (cats: Category[], trail: string[] = []): string[] | null => {
      for (const cat of cats) {
        const nextTrail = [...trail, cat.name];
        if (Number(cat.id) === Number(catId)) return nextTrail;
        if (cat.children && cat.children.length > 0) {
          const found = findPath(cat.children, nextTrail);
          if (found) return found;
        }
      }
      return null;
    };
    const path = findPath(this.treeCategories);
    return path && path.length > 0 ? path.join(' > ') : `Category #${catId}`;
  }

  openCompanyCategoryAssignModal(newCategoryId: number): void {
    this.assignPendingCategoryId = newCategoryId;
    const merged = Array.from(new Set([...this.productCompanyAssignedCategoryIds.map(Number), Number(newCategoryId)]));
    this.assignInitialCategoryIds = merged;
    this.assignSelectedCategoryIds = [...merged];
    this.showCategoryAssignModal = true;
  }

  onMultiCategoriesChanged(ids: number[]): void {
    this.assignSelectedCategoryIds = (ids || []).map(Number);
  }

  closeCategoryAssignModal(): void {
    this.showCategoryAssignModal = false;
  }

  confirmAssignCompanyCategory(): void {
    if (!this.productCompanyId) return;
    this.savingCompanyCategories = true;
    this.companyService.saveAssignedCategories(this.productCompanyId, this.assignSelectedCategoryIds).subscribe({
      next: () => {
        this.savingCompanyCategories = false;
        this.productCompanyAssignedCategoryIds = [...this.assignSelectedCategoryIds];
        this.showCategoryAssignModal = false;
        Swal.fire({
          icon: 'success',
          title: 'Category Assigned',
          text: `${this.productCompanyName} now has access to the selected category.`,
          timer: 1800,
          showConfirmButton: false
        });
      },
      error: (err: any) => {
        this.savingCompanyCategories = false;
        console.error('Failed to assign category:', err);
        Swal.fire('Error', 'Failed to assign category to the company.', 'error');
      }
    });
  }


  /* =========================================================
     IMAGE HANDLING
  ========================================================= */

  onMultipleImageChange(event: any) {

    const files: FileList = event.target.files;

    if (!files) return;

    for (
      let i = 0;
      i < files.length && this.productImages.length < 8;
      i++
    ) {

      const file = files[i];

      if (!file.type.startsWith('image/')) continue;

      const reader = new FileReader();

      reader.onload = () => {

        this.productImages.push({
          file,
          previewUrl: reader.result as string,
          isDefault: this.productImages.length === 0
        });

      };

      reader.readAsDataURL(file);

    }

    event.target.value = '';

  }


  setDefaultImage(index: number) {

    this.productImages.forEach(
      (img, i) => img.isDefault = i === index
    );

  }
  removeImage(url: string) {
    const imgToRemove = this.productImages.find(img => img.previewUrl === url);
    const wasDefault = imgToRemove?.isDefault;

    if (imgToRemove && imgToRemove.id) {
      this.deletedImageIds.push(imgToRemove.id);
    }
    this.productImages = this.productImages.filter(img => img.previewUrl !== url);

    // Re-assign default if the default image was deleted
    if (wasDefault && this.productImages.length > 0) {
      this.productImages[0].isDefault = true;
    }
  }


  // removeImage(removeImagename: string) {
  //   debugger;

  //   // const wasDefault = this.productImages[removeImagename].isDefault;

  //   // this.productImages.splice(index, 1);

  //   // if (wasDefault && this.productImages.length) {
  //   //   this.productImages[0].isDefault = true;
  //   // }

  // }


  /* =========================================================
     SUBMIT
  ========================================================= */

  async onSubmit() {

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    if (this.categoryAccessWarning) {
      const ackKey = `catWarnAck_${this.productId || 0}_${this.selectedCategoryId || 0}`;
      if (localStorage.getItem(ackKey) !== 'true') {
        const compName = this.productCompanyName || 'this company';
        const result = await Swal.fire({
          icon: 'warning',
          title: 'Category Access Warning',
          html: `The <b>${compName}</b> company does not have right for this category.<br/><br/>Do you want to still update the category, as the company who created the product cannot see this product?`,
          showCancelButton: true,
          confirmButtonText: 'Yes',
          cancelButtonText: 'No',
          confirmButtonColor: '#2563eb',
          cancelButtonColor: '#64748b'
        });
        if (!result.isConfirmed) {
          return;
        }
        localStorage.setItem(ackKey, 'true');
      }
    }

    const product: Product = {
      ...this.form.getRawValue(),
      isFeatured: true,
      activeFlag: this.form.get('activeFlag')?.value ?? true
    };
    if (!this.isAdmin && this.editMode) {
      product.status = 'Pending';
    }

    this.loading = true;


    const imagesToSend =
      this.productImages.map(i => ({
        id: i.id,
        file: i.file!,
        isDefault: i.isDefault
      }));


    const req$ =
      this.editMode && this.productId
        ? this.productService.updateProduct(
          this.productId,
          product,
          imagesToSend,
          this.deletedImageIds
        )
        : this.productService.createProduct(
          product,
          imagesToSend
        );


    req$.subscribe({

      next: () => {
        const finishSave = (msg: string) => {
          this.loading = false;
          if (this.isModal) {
            this.productSaved.emit();
            this.closeModal.emit();
            return;
          }
          this.router.navigate(
            ['/management/products'],
            {
              state: {
                snackbar: {
                  message: msg,
                  success: true
                }
              }
            }
          );
        };

        if (this.isAdmin && this.editMode && this.approveOnUpdate && this.productId) {
          const claims = this.authService.getTokenClaims();
          const email =
            claims?.email ||
            claims?.['http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress'] ||
            claims?.sub ||
            '';
          this.productService.ApprovedProductById(this.productId, {
            id: this.productId,
            action: 'Approved',
            remarks: 'Approved during product update',
            email
          } as any).subscribe({
            next: () => finishSave('Product updated and approved!'),
            error: () => finishSave('Product updated (auto-approve failed).')
          });
          return;
        }

        const message =
          this.editMode
            ? 'Product updated successfully!'
            : 'Product added successfully!';
        finishSave(message);
      },

      error: err => {

        this.loading = false;

        console.error(err);

        const msg = err?.error?.message || err?.message || (this.editMode ? 'Product update failed' : 'Product creation failed');
        this.error = msg;
        Swal.fire('Duplicate / Validation Error', msg, 'warning');
        this.showSnackbar(msg, false);

      }

    });

  }


  /* =========================================================
     UTILITIES
  ========================================================= */

  isFieldInvalid(fieldName: string): boolean {

    const field = this.form.get(fieldName);

    return !!(
      field &&
      field.invalid &&
      (field.dirty || field.touched)
    );

  }


  private showSnackbar(
    message: string,
    success: boolean = true
  ) {
    this.snackbar = {
      show: true,
      message,
      success
    };

    setTimeout(() => {
      this.snackbar.show = false;
    }, 5000);
  }


  goBack() {
    if (this.isModal) {
      this.closeModal.emit();
    } else {
      this.router.navigate(['/management/products']);
    }
  }

}