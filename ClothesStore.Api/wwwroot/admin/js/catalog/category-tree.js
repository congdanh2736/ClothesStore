/*
 * ============================================================================
 *  category-tree.js - Tiện ích duyệt cây danh mục cha - con cho Catalog Admin
 * ============================================================================
 */

/**
 * Trả về tập Set chứa rootId và toàn bộ ID các danh mục con/cháu bên dưới nó.
 * @param {Array<{ id: number, parentCategoryId?: number | null }>} categories
 * @param {number} rootId
 * @returns {Set<number>}
 */
export function getDescendantCategoryIds(categories, rootId) {
    const ids = new Set([rootId]);
    const collect = parentId => {
        categories
            .filter(c => c.parentCategoryId === parentId)
            .forEach(c => {
                if (ids.has(c.id)) return;
                ids.add(c.id);
                collect(c.id);
            });
    };
    collect(rootId);
    return ids;
}
