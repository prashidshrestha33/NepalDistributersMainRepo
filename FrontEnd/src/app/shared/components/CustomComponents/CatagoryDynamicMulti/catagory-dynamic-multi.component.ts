import {
  Component,
  Input,
  Output,
  EventEmitter,
  OnInit,
  OnChanges,
  SimpleChanges,
  ChangeDetectorRef
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { NgSelectModule } from '@ng-select/ng-select';
import { CompanyService } from '../../../services/management/company.service';
import { lastValueFrom } from 'rxjs';

export interface MultiCategoryOption {
  id: number;
  name: string;
  parentId: number | null;
  parentName: string;
  depth: number;
  children?: any[];
}

export interface MultiCategoryLevel {
  levelIndex: number;
  options: MultiCategoryOption[];
}

@Component({
  selector: 'app-category-dynamic-multi',
  standalone: true,
  imports: [CommonModule, FormsModule, NgSelectModule],
  templateUrl: './catagory-dynamic-multi.component.html',
  styleUrls: ['./catagory-dynamic-multi.component.css']
})
export class CategoryDynamicMultiComponent implements OnInit, OnChanges {
  @Input() categoriesTree: any[] = [];
  @Input() initialCategoryIds: number[] = [];

  @Output() categoriesChanged = new EventEmitter<number[]>();

  loading = false;
  error: string | null = null;

  levels: MultiCategoryLevel[] = [];
  selectedByLevel: number[][] = [];
  private savedIdSet = new Set<number>();

  private nodeMap = new Map<number, any>();

  constructor(
    private companyService: CompanyService,
    private cdr: ChangeDetectorRef
  ) {}

  ngOnInit(): void {
    this.initTreeAndSelections();
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['categoriesTree'] || changes['initialCategoryIds']) {
      this.initTreeAndSelections();
    }
  }

  private async initTreeAndSelections() {
    this.loading = true;
    this.error = null;

    try {
      let tree = this.categoriesTree;
      if (!tree || tree.length === 0) {
        tree = await lastValueFrom(this.companyService.getCategories());
      }

      this.nodeMap.clear();
      this.indexTree(tree || [], null, '', 0);

      const savedIds = (this.initialCategoryIds || [])
        .map(id => Number(id))
        .filter(id => !Number.isNaN(id) && id > 0);
      this.savedIdSet = new Set<number>(savedIds);

      // Build root level (depth 0)
      const rootOptions: MultiCategoryOption[] = (tree || []).map(c => ({
        id: Number(c.id),
        name: c.name,
        parentId: null,
        parentName: '',
        depth: 0,
        children: c.children || []
      }));

      this.levels = [{ levelIndex: 0, options: rootOptions }];
      this.selectedByLevel = [[]];

      if (savedIds.length > 0) {
        // Trace ancestor paths for all saved IDs so each level dropdown opens dynamically
        const levelSelections = new Map<number, Set<number>>();

        for (const id of savedIds) {
          const path = this.getPathFromRoot(id);
          path.forEach((nodeId, depthIdx) => {
            if (!levelSelections.has(depthIdx)) {
              levelSelections.set(depthIdx, new Set<number>());
            }
            levelSelections.get(depthIdx)!.add(nodeId);
          });
        }

        const maxDepth = Math.max(...Array.from(levelSelections.keys()), 0);
        for (let d = 0; d <= maxDepth; d++) {
          const selectedAtD = Array.from(levelSelections.get(d) || []);
          this.selectedByLevel[d] = selectedAtD;

          // Append next level dropdown if any selected item at depth d has children
          const nextOptions = this.collectChildOptions(selectedAtD, d + 1);
          if (nextOptions.length > 0) {
            this.levels.push({ levelIndex: d + 1, options: nextOptions });
            if (!this.selectedByLevel[d + 1]) {
              this.selectedByLevel[d + 1] = [];
            }
          }
        }
      }

      if (this.initialCategoryIds && this.initialCategoryIds.length > 0) {
        this.emitAllSelected();
      }
    } catch (err) {
      console.error('Failed to initialize multi-select categories:', err);
      this.error = 'Failed to load categories';
    } finally {
      this.loading = false;
      this.cdr.detectChanges();
    }
  }

  private indexTree(nodes: any[], parentId: number | null, parentName: string, depth: number) {
    for (const node of nodes) {
      const id = Number(node.id);
      this.nodeMap.set(id, {
        ...node,
        id,
        parentId,
        parentName,
        depth
      });
      if (node.children && node.children.length > 0) {
        this.indexTree(node.children, id, node.name, depth + 1);
      }
    }
  }

  private getPathFromRoot(targetId: number): number[] {
    const path: number[] = [];
    let current = this.nodeMap.get(Number(targetId));
    while (current) {
      path.unshift(current.id);
      current = current.parentId ? this.nodeMap.get(Number(current.parentId)) : null;
    }
    return path;
  }

  private collectChildOptions(parentIds: number[], childDepth: number): MultiCategoryOption[] {
    const options: MultiCategoryOption[] = [];
    for (const pid of parentIds) {
      const parentNode = this.nodeMap.get(Number(pid));
      if (parentNode && parentNode.children && parentNode.children.length > 0) {
        for (const child of parentNode.children) {
          options.push({
            id: Number(child.id),
            name: child.name,
            parentId: parentNode.id,
            parentName: parentNode.name,
            depth: childDepth,
            children: child.children || []
          });
        }
      }
    }
    return options;
  }

  onLevelSelectionChange(levelIndex: number, selectedIds: number[]) {
    const normalized = (selectedIds || []).map(Number);
    this.selectedByLevel[levelIndex] = normalized;

    // Trim any deeper levels first, then rebuild deeper levels dynamically while preserving still-valid selections
    const oldSelections = this.selectedByLevel.slice(levelIndex + 1);
    this.levels = this.levels.slice(0, levelIndex + 1);
    this.selectedByLevel = this.selectedByLevel.slice(0, levelIndex + 1);

    let currentSelected = normalized;
    let nextDepth = levelIndex + 1;
    let oldOffset = 0;

    while (currentSelected.length > 0) {
      const nextOptions = this.collectChildOptions(currentSelected, nextDepth);
      if (nextOptions.length === 0) break;

      const validOptionIds = new Set(nextOptions.map(o => o.id));
      const preserved = (oldSelections[oldOffset] || [])
        .map(Number)
        .filter(id => validOptionIds.has(id));

      this.levels.push({ levelIndex: nextDepth, options: nextOptions });
      this.selectedByLevel.push(preserved);

      currentSelected = preserved;
      nextDepth++;
      oldOffset++;
    }

    this.emitAllSelected();
  }

  private emitAllSelected() {
    const leafIds = new Set<number>();
    for (let i = 0; i < this.selectedByLevel.length; i++) {
      const levelSel = this.selectedByLevel[i] || [];
      const nextLevelSel = new Set((this.selectedByLevel[i + 1] || []).map(Number));
      const nextOptions = this.levels[i + 1]?.options || [];

      for (const rawId of levelSel) {
        const id = Number(rawId);
        // If any selected item in the next level has this id as its parentId, skip this parent (only emit the leaf/last-assigned)
        const hasSelectedChild = nextOptions.some(
          (opt: any) => Number(opt.parentId) === id && nextLevelSel.has(Number(opt.id))
        );
        if (!hasSelectedChild) {
          leafIds.add(id);
        }
      }
    }
    this.categoriesChanged.emit(Array.from(leafIds));
  }

  isPreviouslySaved(id: number): boolean {
    return this.savedIdSet.has(Number(id));
  }

  isCurrentlySelected(levelIndex: number, id: number): boolean {
    const sel = this.selectedByLevel[levelIndex] || [];
    return sel.includes(Number(id));
  }
}
