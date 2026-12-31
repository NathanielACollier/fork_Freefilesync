// *****************************************************************************
// * Ported from FreeFileSync (C++) base/file_hierarchy.h + base/file_hierarchy.cpp *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   Diamond inheritance (PathInformation / FileSystemObject / ContainerObject)
//   -> pull-up hierarchy: FileSystemObject : ContainerObject; PathInformation's
//   L/R path virtuals fold into ContainerObject as single side-parameterized
//   abstracts. FilePair/SymlinkPair carry unused container state (empty child
//   lists) - small memory cost.
//   SelectSide template parameters -> runtime enum + ternary/if-else;
//   selectParam -> ternary/if-else; getOtherSide -> GetOtherSide() extension
//   (SelectSide.cs).
//   SharedRef/enable_shared_from_this -> class references; FilePair's weak_ptr
//   move link -> strong reference (the .NET GC collects cycles; lifetime
//   difference only for tree-removed move pairs - revisit if Phase 2 needs
//   exact expiry semantics).
//   Stored relPathL_/R_ + updateRelPathsRecursion/propagateChangedItemName ->
//   computed on demand (provably identical values; the C++ machinery existed
//   for the shared-c_str() perf trick, replaced by ordinal value equality;
//   case-insensitive comparisons follow the PathFilter.cs ToUpperInvariant
//   convention).
//   FSObjectVisitor/Accept/RecursiveObjectVisitor -> delegate-based
//   VisitFsObject/VisitFsObjectRecursively (type switch).
//   FolderContainer (raw-name-keyed traversal maps) + FolderComparison/asRange
//   -> deferred to Phase 2 (traversal infrastructure); call sites use
//   List<BaseFolderPair>.
//   i18n _() -> literal English + TODO (Phase 5); formatUtcToLocalTime ->
//   minimal port (culture "d"/"T" approximates %x %X); languageLayoutIsRtl ->
//   false (no translator yet).
//   "assert(false); return ..." fallbacks -> switch-expression discard arms /
//   trailing returns; debug-only asserts -> comments.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Ffs.Afs.Abstract;
using Ffs.Afs.Errors;

namespace Ffs.Core.Model
{
    /*  inheritance diagram (C++ diamond -> C# pull-up):

            ContainerObject (abstract: child lists + Base + path virtuals)
                /|          \
               / |           \
    BaseFolderPair  FileSystemObject (abstract: item state + sync settings)
                       /    |     \
                      /     |      \
              FolderPair FilePair SymlinkPair                            */

    public abstract class ContainerObject
    {
        public FolderPair AddFolder(string itemNameL, FolderAttributes attribL,
                                    string itemNameR, FolderAttributes attribR) //exists on both sides
        {
            FolderPair folder = new(itemNameL, attribL, itemNameR, attribR, this);
            subfolders.Add(folder);
            return folder;
        }

        public FolderPair AddFolder(SelectSide side, string itemName, FolderAttributes attr) //exists on one side only
        {
            //C++: template specializations addFolder<left>/<right> pass a default other side
            return side == SelectSide.Left
                ? AddFolder(itemName, attr, string.Empty, default)
                : AddFolder(string.Empty, default, itemName, attr);
        }

        public FilePair AddFile(string itemNameL, FileAttributes attribL,
                                string itemNameR, FileAttributes attribR) //exists on both sides
        {
            FilePair file = new(itemNameL, attribL, itemNameR, attribR, this);
            files.Add(file);
            return file;
        }

        public FilePair AddFile(SelectSide side, string itemName, FileAttributes attr) //exists on one side only
        {
            //C++: template specializations addFile<left>/<right> pass a default other side
            return side == SelectSide.Left
                ? AddFile(itemName, attr, string.Empty, default)
                : AddFile(string.Empty, default, itemName, attr);
        }

        public SymlinkPair AddSymlink(string itemNameL, LinkAttributes attribL,
                                      string itemNameR, LinkAttributes attribR) //exists on both sides
        {
            SymlinkPair symlink = new(itemNameL, attribL, itemNameR, attribR, this);
            symlinks.Add(symlink);
            return symlink;
        }

        public SymlinkPair AddSymlink(SelectSide side, string itemName, LinkAttributes attr) //exists on one side only
        {
            //C++: template specializations addSymlink<left>/<right> pass a default other side
            return side == SelectSide.Left
                ? AddSymlink(itemName, attr, string.Empty, default)
                : AddSymlink(string.Empty, default, itemName, attr);
        }

        //C++: "MergeSides::execute() requires a structure that doesn't invalidate pointers after push_back()"
        //-> List<T> holds stable references, too
        public IReadOnlyList<FilePair> Files => files;
        public IReadOnlyList<SymlinkPair> Symlinks => symlinks;
        public IReadOnlyList<FolderPair> Subfolders => subfolders;

        public void ClearFiles() => files.Clear();
        public void ClearSymlinks() => symlinks.Clear();
        public void ClearSubfolders() => subfolders.Clear();

        public void FoldersRemoveIf(Predicate<FolderPair> fun) => subfolders.RemoveAll(fun);

        //C++: BaseFolderPair& base_ - stored at construction (ContainerObject(*this) resp. (fsAlias)).
        //C# forbids 'this' in a constructor initializer (CS0027) => compute the value instead;
        //identical results: there is no re-parenting API, so the base never changes after construction.
        public abstract BaseFolderPair Base { get; }

        public void RemoveDoubleEmpty() //remove all invalid entries (where both sides are empty) recursively
        {
            files.RemoveAll(static fsObj => fsObj.IsPairEmpty());
            symlinks.RemoveAll(static fsObj => fsObj.IsPairEmpty());
            subfolders.RemoveAll(static fsObj => fsObj.IsPairEmpty());

            foreach (FolderPair folder in subfolders)
                folder.RemoveDoubleEmpty();
        }

        public virtual void Flip()
        {
            foreach (FilePair file in files)
                file.Flip();
            foreach (SymlinkPair symlink in symlinks)
                symlink.Flip();
            foreach (FolderPair folder in subfolders)
                folder.Flip();
            //C++: std::swap(relPathL_, relPathR_) - GONE: relative paths are computed on demand
        }

        //C++: PathInformation (folded into the pull-up hierarchy): single side-parameterized path virtuals
        public abstract AbstractPath GetAbstractPath(SelectSide side);
        public abstract string GetRelativePath(SelectSide side); //get path relative to base sync dir (without leading/trailing FILE_NAME_SEPARATOR)

        private readonly List<FilePair> files = [];
        private readonly List<SymlinkPair> symlinks = [];
        private readonly List<FolderPair> subfolders = [];
    }

    //------------------------------------------------------------------

    public sealed class BaseFolderPair : ContainerObject
    {
        public BaseFolderPair(AbstractPath folderPathLeft,
                              BaseFolderStatus folderStatusLeft,
                              AbstractPath folderPathRight,
                              BaseFolderStatus folderStatusRight,
                              PathFilter filter,
                              CompareVariant cmpVar,
                              uint fileTimeTolerance,
                              IReadOnlyList<uint> ignoreTimeShiftMinutes) //C++: ContainerObject(*this) - see Base
        {
            this.filter = filter;
            this.cmpVar = cmpVar;
            this.fileTimeTolerance = fileTimeTolerance;
            this.ignoreTimeShiftMinutes = new List<uint>(ignoreTimeShiftMinutes); //C++: const vector member (defensive copy)
            this.folderStatusLeft = folderStatusLeft;
            this.folderStatusRight = folderStatusRight;
            this.folderPathLeft = folderPathLeft;
            this.folderPathRight = folderPathRight;
        }

        public override BaseFolderPair Base => this; //C++: ContainerObject(*this) - trust that *this is not yet fully constructed!

        public BaseFolderStatus GetFolderStatus(SelectSide side) => //base folder status at the time of comparison!
            side == SelectSide.Left ? folderStatusLeft : folderStatusRight;

        public void SetFolderStatus(SelectSide side, BaseFolderStatus value) //update after creating the directory in FFS
        {
            if (side == SelectSide.Left)
                folderStatusLeft = value;
            else
                folderStatusRight = value;
        }

        //get settings which were used while creating BaseFolderPair:
        public PathFilter GetFilter() => filter; //filter used while scanning directory: represents sub-view of actual files!
        public CompareVariant GetCompVariant() => cmpVar;
        public uint GetFileTimeTolerance() => fileTimeTolerance;
        public IReadOnlyList<uint> GetIgnoredTimeShift() => ignoreTimeShiftMinutes;

        public override void Flip()
        {
            base.Flip(); //C++: ContainerObject::flip() (child elements)
            (folderStatusLeft, folderStatusRight) = (folderStatusRight, folderStatusLeft);
            (folderPathLeft, folderPathRight) = (folderPathRight, folderPathLeft);
        }

        public override AbstractPath GetAbstractPath(SelectSide side) =>
            side == SelectSide.Left ? folderPathLeft : folderPathRight;

        public override string GetRelativePath(SelectSide side) => string.Empty; //root: C++ stores "" (relPath is never updated on the base)

        private readonly PathFilter filter; //filter used while scanning directory: represents sub-view of actual files!
        private readonly CompareVariant cmpVar;
        private readonly uint fileTimeTolerance;
        private readonly IReadOnlyList<uint> ignoreTimeShiftMinutes;

        private BaseFolderStatus folderStatusLeft;
        private BaseFolderStatus folderStatusRight;

        private AbstractPath folderPathLeft;
        private AbstractPath folderPathRight;
    }

    //------------------------------------------------------------------

    public abstract class FileSystemObject : ContainerObject
    {
        protected FileSystemObject(string itemNameL,
                                   string itemNameR,
                                   ContainerObject parentObj) //C++: ContainerObject(static_cast<FileSystemObject&>(*this)) - see Base
        {
            this.itemNameL = itemNameL; //C++: itemNameR_(itemNameL == itemNameR ? itemNameL : itemNameR) - c_str() sharing; value equality makes it unnecessary
            this.itemNameR = itemNameR;
            Parent = parentObj;
            //C++: FileSystemObject::notifySyncCfgChanged(); //non-virtual call! (=> anyway in a constructor!)
            //C# virtual dispatch reaches the most-derived override - FolderPair's cache reset is a harmless no-op here (field is still null)
            NotifySyncCfgChanged();
        }

        public bool IsPairEmpty() => IsEmpty(SelectSide.Left) && IsEmpty(SelectSide.Right); //true, if both sides are empty

        public bool IsEmpty(SelectSide side) =>
            (side == SelectSide.Left ? itemNameL : itemNameR).Length == 0;

        //path getters always return valid values, even if IsEmpty(side)!
        public string GetItemName(SelectSide side) //case sensitive!
        {
            string itemName = side == SelectSide.Left ? itemNameL : itemNameR; //empty if not existing
            if (itemName.Length != 0)
                return itemName;
            return side == SelectSide.Left ? itemNameR : itemNameL; //C++: selectParam<getOtherSide<side>>(...) - the *other* side's name
        }

        public bool HasEquivalentItemNames() //*quick* check if left/right names are equivalent when ignoring Unicode normalization forms
        {
            if (string.Equals(itemNameL, itemNameR, StringComparison.Ordinal) || //C++: same c_str() (most likely case)
                itemNameL.Length == 0 || itemNameR.Length == 0)
                return true;

            //C++: getUnicodeNormalForm(lhs) == getUnicodeNormalForm(rhs) - Unicode NFC ("native") normalization.
            //The C++ slow path also repairs broken UTF encodings + Unicode non-characters (getValidUtf); .NET
            //strings are always valid UTF-16, so only the normalization itself is replicated here.
            return string.Equals(itemNameL.Normalize(NormalizationForm.FormC),
                                 itemNameR.Normalize(NormalizationForm.FormC),
                                 StringComparison.Ordinal);
        }

        //for use during compare() only:
        public abstract void SetCategoryConflict(string description);

        //comparison result
        public abstract CompareFileResult GetCategory();
        public abstract string GetCategoryCustomDescription(); //optional

        //sync settings
        public void SetSyncDir(SyncDirection newDir)
        {
            syncDir = newDir;
            syncDirectionConflict = string.Empty;

            NotifySyncCfgChanged();
        }

        public void SetSyncDirConflict(string description) //set syncDir = SyncDirection.None + fill conflict description
        {
            //C++: assert(!description.empty());
            syncDir = SyncDirection.None;
            syncDirectionConflict = description;

            NotifySyncCfgChanged();
        }

        public bool IsActive() => selectedForSync;

        public void SetActive(bool active)
        {
            selectedForSync = active;
            NotifySyncCfgChanged();
        }

        //sync operation
        public virtual SyncOperation TestSyncOperation(SyncDirection testSyncDir) => //semantics: "what if"! assumes "active, no conflict, no recursion (directory)!
            ComputeIsolatedSyncOperation(this, true, testSyncDir, false);
        //C++ comment: SyncOperation FolderPair::testSyncOperation() const -> no recursion: we do NOT consider child elements when testing!

        public virtual SyncOperation GetSyncOperation() => GetIsolatedSyncOperation();
        //do *not* make a virtual call to TestSyncOperation()! See FilePair::TestSyncOperation()! <- better not implement one in terms of the other!!!

        public string GetSyncOpConflict() //return conflict when determining sync direction or (still unresolved) conflict during categorization
        {
            //C++: assert(getSyncOperation() == SO_UNRESOLVED_CONFLICT);
            return syncDirectionConflict;
        }

        public ContainerObject Parent { get; }

        public override BaseFolderPair Base => Parent.Base; //C++: parent_.getBase()

        public bool PassFileFilter(PathFilter filter) //optimized for perf!
        {
            //C++: assert(!dynamic_cast<const FolderPair*>(this)); - FolderPair has PassDirFilter() instead
            string relPathL = GetRelativePath(SelectSide.Left);

            if (!filter.PassFileFilter(relPathL))
                return false;

            //C++: shared-c_str() <=> value equality (class invariant), see header note
            if (string.Equals(Parent.GetRelativePath(SelectSide.Left), Parent.GetRelativePath(SelectSide.Right), StringComparison.Ordinal) && //perf!
                string.Equals(GetItemName(SelectSide.Left), GetItemName(SelectSide.Right), StringComparison.Ordinal))
                return true;

            string relPathR = GetRelativePath(SelectSide.Right);

            if (FileHierarchy.EqualNoCase(relPathL, relPathR)) //case-insensitive comparison
                return true;

            return filter.PassFileFilter(relPathR);
        }

        public override void Flip()
        {
            base.Flip(); //C++: (diamond: FileSystemObject::flip() doesn't call ContainerObject::flip(); the pull-up chain does)
            (itemNameL, itemNameR) = (itemNameR, itemNameL);
            NotifySyncCfgChanged();
        }

        public void SetItemName(SelectSide side, string itemName)
        {
            //C++: assert(!itemName.empty()); assert(!isPairEmpty());
            if (side == SelectSide.Left)
                itemNameL = itemName;
            else
                itemNameR = itemName;
            //C++: c_str() invariant re-establishment + propagateChangedItemName() - GONE:
            //relative paths are computed on demand; value equality replaces the shared-c_str() trick
        }

        protected virtual void NotifySyncCfgChanged()
        {
            if (Parent is FileSystemObject fsParent) //C++: dynamic_cast<FileSystemObject*>(&parent_)
                fsParent.NotifySyncCfgChanged(); //propagate!
        }

        protected void RemoveFsObject(SelectSide side)
        {
            //C++: selectParam<side>(itemNameL_, itemNameR_) - clear this side; the if-branch's
            //"copy other side's (empty) name" is a roundabout clear preserving the c_str() class invariant
            if (side == SelectSide.Left)
                itemNameL = string.Empty;
            else
                itemNameR = string.Empty;

            if (IsEmpty(side.GetOtherSide()))
            {
                SetSyncDir(SyncDirection.None); //calls NotifySyncCfgChanged()
            }
            else
            {
                //keep current syncDir_
                NotifySyncCfgChanged(); //needed!?
            }
            //C++: propagateChangedItemName<side>() - GONE: relative paths are computed on demand
        }

        public override AbstractPath GetAbstractPath(SelectSide side) =>
            AbstractFileSystem.AppendRelPath(Base.GetAbstractPath(side), GetRelativePath(side));

        public override string GetRelativePath(SelectSide side) =>
            FilePath.AppendPath(Parent.GetRelativePath(side), GetItemName(side));

        //C++: free function getIsolatedSyncOperation() (file_hierarchy.cpp) - the sync operation reflecting
        //this item's own state only (no child recursion, no move optimization). Non-virtual instance wrapper:
        //FilePair's move optimization queries another item's isolated operation without re-entering the
        //virtual GetSyncOperation() (C++ uses an explicit FileSystemObject:: qualification for the same reason).
        internal SyncOperation GetIsolatedSyncOperation() =>
            ComputeIsolatedSyncOperation(this, selectedForSync, syncDir, syncDirectionConflict.Length != 0);

        private static SyncOperation ComputeIsolatedSyncOperation(FileSystemObject fsObj,
                                                                   bool selectedForSync,
                                                                   SyncDirection syncDir,
                                                                   bool hasDirectionConflict)
        {
            //C++: assert(!hasDirectionConflict || syncDir == SyncDirection::none);

            if (fsObj.IsEmpty(SelectSide.Left) || fsObj.IsEmpty(SelectSide.Right))
            {
                if (!selectedForSync)
                    return SyncOperation.SoDoNothing;

                if (hasDirectionConflict)
                    return SyncOperation.SoUnresolvedConflict;

                if (fsObj.IsEmpty(SelectSide.Left))
                {
                    if (fsObj.IsEmpty(SelectSide.Right)) //both sides empty: should only occur temporarily, if ever
                        return SyncOperation.SoEqual;
                    else //right-only
                        return syncDir switch
                        {
                            SyncDirection.Left => SyncOperation.SoCreateLeft,
                            SyncDirection.Right => SyncOperation.SoDeleteRight,
                            SyncDirection.None => SyncOperation.SoDoNothing,
                            _ => throw new InvalidOperationException("Contract violation!"), //C++: std::logic_error - unreachable for defined enum values
                        };
                }
                else //left-only
                    return syncDir switch
                    {
                        SyncDirection.Left => SyncOperation.SoDeleteLeft,
                        SyncDirection.Right => SyncOperation.SoCreateRight,
                        SyncDirection.None => SyncOperation.SoDoNothing,
                        _ => throw new InvalidOperationException("Contract violation!"),
                    };
            }
            //--------------------------------------------------------------
            //C++: identical lambdas for FilePair + SymlinkPair -> shared local function (parameter: content category)
            SyncOperation GetContentSyncOperation(FileSystemObject item, FileContentCategory contentCategory)
            {
                if (contentCategory == FileContentCategory.Equal && item.HasEquivalentItemNames()) //a.k.a. FILE_EQUAL / SYMLINK_EQUAL
                {
                    //C++: assert(syncDir == SyncDirection::none);
                    return SyncOperation.SoEqual; //no matter if "conflict" (e.g. traversal error) or "not selected"
                }

                if (!selectedForSync)
                    return SyncOperation.SoDoNothing;

                if (hasDirectionConflict)
                    return SyncOperation.SoUnresolvedConflict;

                return contentCategory switch
                {
                    FileContentCategory.Unknown or FileContentCategory.LeftNewer or FileContentCategory.RightNewer
                        or FileContentCategory.InvalidTime or FileContentCategory.Different or FileContentCategory.Conflict
                        => syncDir switch
                        {
                            SyncDirection.Left => SyncOperation.SoOverwriteLeft,
                            SyncDirection.Right => SyncOperation.SoOverwriteRight,
                            SyncDirection.None => SyncOperation.SoDoNothing,
                            _ => throw new InvalidOperationException("Contract violation!"),
                        },
                    FileContentCategory.Equal => syncDir switch
                        {
                            SyncDirection.Left => SyncOperation.SoRenameLeft,
                            SyncDirection.Right => SyncOperation.SoRenameRight,
                            SyncDirection.None => SyncOperation.SoDoNothing,
                            _ => throw new InvalidOperationException("Contract violation!"),
                        },
                    _ => throw new InvalidOperationException("Contract violation!"),
                };
            }

            SyncOperation? result = null;
            FileHierarchy.VisitFsObject(fsObj,
                folder => //see FolderPair::getCategory()
                {
                    if (folder.HasEquivalentItemNames()) //a.k.a. DIR_EQUAL
                    {
                        //C++: assert(syncDir == SyncDirection::none);
                        result = SyncOperation.SoEqual; //no matter if "conflict" (e.g. traversal error) or "not selected"
                        return;
                    }

                    if (!selectedForSync)
                    {
                        result = SyncOperation.SoDoNothing;
                        return;
                    }

                    if (hasDirectionConflict)
                    {
                        result = SyncOperation.SoUnresolvedConflict;
                        return;
                    }

                    result = syncDir switch
                    {
                        SyncDirection.Left => SyncOperation.SoRenameLeft,
                        SyncDirection.Right => SyncOperation.SoRenameRight,
                        SyncDirection.None => SyncOperation.SoDoNothing,
                        _ => throw new InvalidOperationException("Contract violation!"), //C++: std::logic_error
                    };
                },
                file => result = GetContentSyncOperation(file, file.GetContentCategory()),
                symlink => result = GetContentSyncOperation(symlink, symlink.GetContentCategory()));
            return result!.Value; //C++: return *result; - the visit always engages result (contract asserts)
        }

        private bool selectedForSync = true;

        private SyncDirection syncDir = SyncDirection.None;
        private string syncDirectionConflict = string.Empty; //non-empty if we have a conflict setting sync-direction

        private string itemNameL = string.Empty; //use as indicator: empty means "not existing on this side"
        private string itemNameR = string.Empty;
    }

    //------------------------------------------------------------------

    public sealed class FolderPair : FileSystemObject
    {
        public FolderPair(string itemNameL, FolderAttributes attrL, //use empty itemName if "not existing"
                          string itemNameR, FolderAttributes attrR,
                          ContainerObject parentObj) :
            base(itemNameL, itemNameR, parentObj)
        {
            this.attrL = attrL;
            this.attrR = attrR;
        }

        public override CompareFileResult GetCategory()
        {
            if (categoryConflict.Length != 0)
                return CompareFileResult.FileConflict;

            if (IsEmpty(SelectSide.Left))
            {
                if (IsEmpty(SelectSide.Right))
                    return CompareFileResult.FileEqual;
                else
                    return CompareFileResult.FileRightOnly;
            }
            else
            {
                if (IsEmpty(SelectSide.Right))
                    return CompareFileResult.FileLeftOnly;
                else
                    return HasEquivalentItemNames() ? CompareFileResult.FileEqual : CompareFileResult.FileRenamed;
            }
        }

        public CompareDirResult GetDirCategory() => (CompareDirResult)GetCategory();

        public bool IsFollowedSymlink(SelectSide side)
        {
            //C++: assert(!isEmpty<side>());
            return side == SelectSide.Left ? attrL.IsFollowedSymlink : attrR.IsFollowedSymlink;
        }

        public override SyncOperation GetSyncOperation()
        {
            if (syncOpBuffered is null) //redetermine...
            {
                //suggested operation *not* considering child elements
                syncOpBuffered = base.GetSyncOperation(); //C++: FileSystemObject::getSyncOperation()

                //action for child elements may occassionally have to overwrite parent task:
                switch (syncOpBuffered.Value)
                {
                    case SyncOperation.SoOverwriteLeft: //C++: assert(false); [[fallthrough]];
                    case SyncOperation.SoOverwriteRight:
                    case SyncOperation.SoMoveLeftFrom:
                    case SyncOperation.SoMoveLeftTo:
                    case SyncOperation.SoMoveRightFrom:
                    case SyncOperation.SoMoveRightTo:
                    case SyncOperation.SoCreateLeft:
                    case SyncOperation.SoCreateRight:
                    case SyncOperation.SoRenameLeft:
                    case SyncOperation.SoRenameRight:
                    case SyncOperation.SoEqual:
                        break; //take over suggestion, no problem for child-elements
                    case SyncOperation.SoDeleteLeft:
                    case SyncOperation.SoDeleteRight:
                    case SyncOperation.SoDoNothing:
                    case SyncOperation.SoUnresolvedConflict:
                        if (IsEmpty(SelectSide.Left))
                        {
                            //1. if at least one child-element is to be created, make sure parent folder is created also
                            //note: this automatically fulfills "create parent folders even if excluded"
                            if (HasDirectChild(this, static fsObj =>
                            {
                                //C++: assert(!fsObj.isPairEmpty() || fsObj.getSyncOperation() == SO_DO_NOTHING);
                                SyncOperation op = fsObj.GetSyncOperation();
                                return op == SyncOperation.SoCreateLeft ||
                                       op == SyncOperation.SoMoveLeftTo;
                            }))
                                syncOpBuffered = SyncOperation.SoCreateLeft;
                            //2. cancel parent deletion if only a single child is not also scheduled for deletion
                            else if (syncOpBuffered.Value == SyncOperation.SoDeleteRight &&
                                     HasDirectChild(this, static fsObj =>
                            {
                                if (fsObj.IsPairEmpty())
                                    return false; //fsObj may already be empty because it once contained a "move source"
                                SyncOperation op = fsObj.GetSyncOperation();
                                return op != SyncOperation.SoDeleteRight &&
                                       op != SyncOperation.SoMoveRightFrom;
                            }))
                                syncOpBuffered = SyncOperation.SoDoNothing;
                        }
                        else if (IsEmpty(SelectSide.Right))
                        {
                            if (HasDirectChild(this, static fsObj =>
                            {
                                //C++: assert(!fsObj.isPairEmpty() || fsObj.getSyncOperation() == SO_DO_NOTHING);
                                SyncOperation op = fsObj.GetSyncOperation();
                                return op == SyncOperation.SoCreateRight ||
                                       op == SyncOperation.SoMoveRightTo;
                            }))
                                syncOpBuffered = SyncOperation.SoCreateRight;
                            else if (syncOpBuffered.Value == SyncOperation.SoDeleteLeft &&
                                     HasDirectChild(this, static fsObj =>
                            {
                                if (fsObj.IsPairEmpty())
                                    return false;
                                SyncOperation op = fsObj.GetSyncOperation();
                                return op != SyncOperation.SoDeleteLeft &&
                                       op != SyncOperation.SoMoveLeftFrom;
                            }))
                                syncOpBuffered = SyncOperation.SoDoNothing;
                        }
                        break;
                }
            }
            return syncOpBuffered.Value;
        }

        //C++: anonymous-namespace helper (file_hierarchy.cpp): any_of over the three child lists
        private static bool HasDirectChild(ContainerObject conObj, Predicate<FileSystemObject> p)
        {
            foreach (FilePair file in conObj.Files)
                if (p(file))
                    return true;
            foreach (SymlinkPair symlink in conObj.Symlinks)
                if (p(symlink))
                    return true;
            foreach (FolderPair folder in conObj.Subfolders)
                if (p(folder))
                    return true;
            return false;
        }

        public void SetSyncedTo(SelectSide sideTrg, bool isSymlinkTrg, bool isSymlinkSrc) //call after successful sync
        {
            if (sideTrg == SelectSide.Left)
            {
                attrL = new FolderAttributes(isSymlinkTrg);
                attrR = new FolderAttributes(isSymlinkSrc);
            }
            else
            {
                attrR = new FolderAttributes(isSymlinkTrg);
                attrL = new FolderAttributes(isSymlinkSrc);
            }

            SetItemName(sideTrg, GetItemName(sideTrg.GetOtherSide()));

            categoryConflict = string.Empty;
            SetSyncDir(SyncDirection.None);
        }

        public bool PassDirFilter(PathFilter filter, out bool childItemMightMatch) //optimized for perf!
        {
            string relPathL = GetRelativePath(SelectSide.Left);

            if (filter.PassDirFilter(relPathL, out childItemMightMatch))
            {
                if (string.Equals(relPathL, GetRelativePath(SelectSide.Right), StringComparison.Ordinal)) //perf! C++: shared c_str() <=> value equality
                    return true;

                string relPathR = GetRelativePath(SelectSide.Right);
                return FileHierarchy.EqualNoCase(relPathL, relPathR) || //case-insensitive comparison
                       filter.PassDirFilter(relPathR, out childItemMightMatch);
            }
            else
            {
                if (childItemMightMatch &&
                    !string.Equals(relPathL, GetRelativePath(SelectSide.Right), StringComparison.Ordinal))
                {
                    string relPathR = GetRelativePath(SelectSide.Right);
                    if (!FileHierarchy.EqualNoCase(relPathL, relPathR)) //case-insensitive comparison
                        _ = filter.PassDirFilter(relPathR, out childItemMightMatch); //hint update!
                }
                return false;
            }
        }

        public override void Flip()
        {
            base.Flip(); //C++: ContainerObject::flip() + FileSystemObject::flip() (pull-up chain)
            (attrL, attrR) = (attrR, attrL);
        }

        public override void SetCategoryConflict(string description)
        {
            //C++: assert(!description.empty());
            categoryConflict = description;
        }

        public override string GetCategoryCustomDescription() => categoryConflict; //optional

        public void RemoveItem(SelectSide side)
        {
            foreach (FilePair file in Files)
                file.RemoveItem(side);
            foreach (SymlinkPair symlink in Symlinks)
                symlink.RemoveItem(side);
            foreach (FolderPair folder in Subfolders)
                folder.RemoveItem(side);

            if (side == SelectSide.Left)
                attrL = default;
            else
                attrR = default;
            RemoveFsObject(side);
        }

        protected override void NotifySyncCfgChanged()
        {
            syncOpBuffered = null; //invalidate cache (C++: syncOpBuffered_ = {}): child elements may have changed
            base.NotifySyncCfgChanged();
        }

        private SyncOperation? syncOpBuffered; //determining sync-op for directory may be expensive as it depends on child-objects => buffer

        private FolderAttributes attrL;
        private FolderAttributes attrR;

        private string categoryConflict = string.Empty;
    }

    //------------------------------------------------------------------

    public sealed class FilePair : FileSystemObject
    {
        public FilePair(string itemNameL, //use empty string if "not existing"
                        FileAttributes attrL,
                        string itemNameR, //
                        FileAttributes attrR,
                        ContainerObject parentObj) :
            base(itemNameL, itemNameR, parentObj)
        {
            this.attrL = attrL;
            this.attrR = attrR;
        }

        public override CompareFileResult GetCategory()
        {
            //C++: assert(contentCategory_ == FileContentCategory::conflict ||
            //            (isEmpty<SelectSide::left>() || isEmpty<SelectSide::right>()) == (contentCategory_ == FileContentCategory::unknown));
            //C++: assert(contentCategory_ != FileContentCategory::conflict || !categoryDescr_.empty());

            if (contentCategory == FileContentCategory.Conflict)
            {
                //C++: assert(!categoryDescr_.empty());
                return CompareFileResult.FileConflict;
            }

            if (IsEmpty(SelectSide.Left))
            {
                if (IsEmpty(SelectSide.Right))
                    return CompareFileResult.FileEqual;
                else
                    return CompareFileResult.FileRightOnly;
            }
            else
            {
                if (IsEmpty(SelectSide.Right))
                    return CompareFileResult.FileLeftOnly;
                else
                {
                    //Caveat:
                    //1. FILE_EQUAL may only be set if names match in case: InSyncFolder's mapping tables use file name as a key! see db_file.cpp
                    //2. harmonize with "bool stillInSync()" in algorithm.cpp, FilePair::setSyncedTo() in file_hierarchy.h
                    //3. FILE_EQUAL is expected to mean identical file sizes! See InSyncFile
                    return contentCategory switch
                    {
                        FileContentCategory.Unknown or FileContentCategory.Conflict => CompareFileResult.FileConflict, //C++: assert(false);
                        FileContentCategory.Equal => HasEquivalentItemNames() ? CompareFileResult.FileEqual : CompareFileResult.FileRenamed,
                        FileContentCategory.LeftNewer => CompareFileResult.FileLeftNewer,
                        FileContentCategory.RightNewer => CompareFileResult.FileRightNewer,
                        FileContentCategory.InvalidTime => CompareFileResult.FileTimeInvalid,
                        FileContentCategory.Different => CompareFileResult.FileDifferentContent,
                        _ => throw new InvalidOperationException("Contract violation!"), //C++: std::logic_error - unreachable for defined enum values
                    };
                }
            }
        }

        public long GetLastWriteTime(SelectSide side)
        {
            //C++: assert(!isEmpty<side>());
            return side == SelectSide.Left ? attrL.ModTime : attrR.ModTime;
        }

        public ulong GetFileSize(SelectSide side)
        {
            //C++: assert(!isEmpty<side>());
            return side == SelectSide.Left ? attrL.FileSize : attrR.FileSize;
        }

        public bool IsFollowedSymlink(SelectSide side)
        {
            //C++: assert(!isEmpty<side>());
            return side == SelectSide.Left ? attrL.IsFollowedSymlink : attrR.IsFollowedSymlink;
        }

        public FileAttributes GetAttributes(SelectSide side)
        {
            //C++: assert(!isEmpty<side>());
            return side == SelectSide.Left ? attrL : attrR;
        }

        public ulong GetFilePrint(SelectSide side)
        {
            //C++: assert(!isEmpty<side>());
            return side == SelectSide.Left ? attrL.FilePrint : attrR.FilePrint;
        }

        public void ClearFilePrint(SelectSide side)
        {
            if (side == SelectSide.Left)
                attrL = attrL with { FilePrint = 0 };
            else
                attrR = attrR with { FilePrint = 0 };
        }

        public void SetMovePair(FilePair? reference) //reference to corresponding moved/renamed file
        {
            FilePair? refOld = GetMovePair();
            if (!ReferenceEquals(reference, refOld)) //C++: pointer comparison
            {
                if (refOld is not null)
                    refOld.movePair = null; //C++: refOld->moveFileRef_.reset();

                if (reference is not null)
                {
                    FilePair? refOld2 = reference.GetMovePair();
                    //C++: assert(!refOld2); //destroying already exising pair!? why?
                    if (refOld2 is not null)
                        refOld2.movePair = null;

                    movePair = reference;        //C++: moveFileRef_ = ref->shared_from_this();
                    reference.movePair = this;   //C++: ref->moveFileRef_ = shared_from_this();
                }
                else
                    movePair = null;
            }
            //C++: else assert(!ref); //are we called needlessly!?
        }

        public FilePair? GetMovePair() //may be null
        {
            //C++: weak_ptr "expired()" check + lock() - .NET: strong reference (the GC collects cycles);
            //lifetime difference only for tree-removed move pairs (see header note)
            //C++: assert(!ref || (isEmpty<SelectSide::left>() != isEmpty<SelectSide::right>()));
            //C++: assert(!ref || ref->moveFileRef_.lock().get() == this); //both ends should agree
            return movePair;
        }

        public override SyncOperation TestSyncOperation(SyncDirection testSyncDir) => //semantics: "what if"! assumes "active, no conflict, no recursion (directory)!
            ApplyMoveOptimization(base.TestSyncOperation(testSyncDir)); //C++: FileSystemObject::testSyncOperation(testSyncDir)

        public override SyncOperation GetSyncOperation() =>
            ApplyMoveOptimization(base.GetSyncOperation()); //C++: FileSystemObject::getSyncOperation()

        public void SetSyncedTo(SelectSide sideTrg,
                                ulong fileSize,
                                long lastWriteTimeTrg,
                                long lastWriteTimeSrc,
                                ulong filePrintTrg,
                                ulong filePrintSrc,
                                bool isSymlinkTrg,
                                bool isSymlinkSrc) //call after successful sync
        {
            SetMovePair(null); //cut ties between "move" pairs

            if (sideTrg == SelectSide.Left)
            {
                attrL = new FileAttributes(lastWriteTimeTrg, fileSize, filePrintTrg, isSymlinkTrg);
                attrR = new FileAttributes(lastWriteTimeSrc, fileSize, filePrintSrc, isSymlinkSrc);
            }
            else
            {
                attrR = new FileAttributes(lastWriteTimeTrg, fileSize, filePrintTrg, isSymlinkTrg);
                attrL = new FileAttributes(lastWriteTimeSrc, fileSize, filePrintSrc, isSymlinkSrc);
            }

            SetItemName(sideTrg, GetItemName(sideTrg.GetOtherSide()));

            contentCategory = FileContentCategory.Equal;
            categoryDescr = string.Empty;
            SetSyncDir(SyncDirection.None);
        }

        public override void Flip()
        {
            base.Flip(); //C++: FileSystemObject::flip() (the empty child-list walk of the pull-up is a harmless no-op)
            (attrL, attrR) = (attrR, attrL);

            contentCategory = contentCategory switch
            {
                FileContentCategory.LeftNewer => FileContentCategory.RightNewer,
                FileContentCategory.RightNewer => FileContentCategory.LeftNewer,
                _ => contentCategory, //unknown/equal/invalidTime/different/conflict: unchanged
            };
        }

        public override void SetCategoryConflict(string description)
        {
            //C++: assert(!description.empty());
            categoryDescr = description;
            contentCategory = FileContentCategory.Conflict;
        }

        public void SetCategoryInvalidTime(string description)
        {
            //C++: assert(!description.empty());
            categoryDescr = description;
            contentCategory = FileContentCategory.InvalidTime;
        }

        public override string GetCategoryCustomDescription() => categoryDescr; //optional

        public void SetContentCategory(FileContentCategory category)
        {
            //C++: assert(!isEmpty<SelectSide::left>() && !isEmpty<SelectSide::right>());
            //C++: assert(category != FileContentCategory::unknown);
            contentCategory = category;
        }

        public FileContentCategory GetContentCategory()
        {
            //C++: assert(!isEmpty<SelectSide::left>() && !isEmpty<SelectSide::right>());
            return contentCategory;
        }

        public void RemoveItem(SelectSide side)
        {
            if (IsEmpty(side.GetOtherSide()))
                SetMovePair(null); //cut ties between "move" pairs

            if (side == SelectSide.Left)
                attrL = default;
            else
                attrR = default;
            contentCategory = FileContentCategory.Unknown;
            RemoveFsObject(side);
        }

        private SyncOperation ApplyMoveOptimization(SyncOperation op)
        {
            /* check whether we can optimize "create + delete" via "move":
               note: as long as we consider "create + delete" cases only, detection of renamed files, should be fine even for "binary" comparison variant!       */
            bool MovePairHasOp(FilePair file, SyncOperation op2)
            {
                FilePair? refFile = file.GetMovePair();
                if (refFile is not null)
                    return refFile.GetIsolatedSyncOperation() == op2; //C++: refFile->FileSystemObject::getSyncOperation() - do *not* make a virtual call!
                return false;
            }

            switch (op)
            {
                case SyncOperation.SoCreateLeft:
                    if (MovePairHasOp(this, SyncOperation.SoDeleteLeft))
                        return SyncOperation.SoMoveLeftTo;
                    break;
                case SyncOperation.SoDeleteLeft:
                    if (MovePairHasOp(this, SyncOperation.SoCreateLeft))
                        return SyncOperation.SoMoveLeftFrom;
                    break;
                case SyncOperation.SoCreateRight:
                    if (MovePairHasOp(this, SyncOperation.SoDeleteRight))
                        return SyncOperation.SoMoveRightTo;
                    break;
                case SyncOperation.SoDeleteRight:
                    if (MovePairHasOp(this, SyncOperation.SoCreateRight))
                        return SyncOperation.SoMoveRightFrom;
                    break;
                    //C++: all other operations pass through unchanged
            }
            return op;
        }

        private FileAttributes attrL;
        private FileAttributes attrR;

        private FilePair? movePair; //optional, filled by DetectMovedFiles::findAndSetMovePair()

        private FileContentCategory contentCategory = FileContentCategory.Unknown;
        private string categoryDescr = string.Empty; //optional: custom category description (e.g. FileContentCategory.Conflict or InvalidTime)
    }

    //------------------------------------------------------------------

    public sealed class SymlinkPair : FileSystemObject //models an unresolved symbolic link: followed-links should go in FilePair/FolderPair
    {
        public SymlinkPair(string itemNameL, //use empty string if "not existing"
                           LinkAttributes attrL,
                           string itemNameR, //use empty string if "not existing"
                           LinkAttributes attrR,
                           ContainerObject parentObj) :
            base(itemNameL, itemNameR, parentObj)
        {
            this.attrL = attrL;
            this.attrR = attrR;
        }

        public override CompareFileResult GetCategory()
        {
            //C++: assert(contentCategory_ == FileContentCategory::conflict ||
            //            (isEmpty<SelectSide::left>() || isEmpty<SelectSide::right>()) == (contentCategory_ == FileContentCategory::unknown));
            //C++: assert(contentCategory_ != FileContentCategory::conflict || !categoryDescr_.empty());

            if (contentCategory == FileContentCategory.Conflict)
            {
                //C++: assert(!categoryDescr_.empty());
                return CompareFileResult.FileConflict;
            }

            if (IsEmpty(SelectSide.Left))
            {
                if (IsEmpty(SelectSide.Right))
                    return CompareFileResult.FileEqual;
                else
                    return CompareFileResult.FileRightOnly;
            }
            else
            {
                if (IsEmpty(SelectSide.Right))
                    return CompareFileResult.FileLeftOnly;
                else
                {
                    //Caveat:
                    //1. SYMLINK_EQUAL may only be set if names match in case: InSyncFolder's mapping tables use link name as a key! see db_file.cpp
                    //2. harmonize with "bool stillInSync()" in algorithm.cpp, FilePair::setSyncedTo() in file_hierarchy.h
                    return contentCategory switch
                    {
                        FileContentCategory.Unknown or FileContentCategory.Conflict => CompareFileResult.FileConflict, //C++: assert(false);
                        FileContentCategory.Equal => HasEquivalentItemNames() ? CompareFileResult.FileEqual : CompareFileResult.FileRenamed,
                        FileContentCategory.LeftNewer => CompareFileResult.FileLeftNewer,
                        FileContentCategory.RightNewer => CompareFileResult.FileRightNewer,
                        FileContentCategory.InvalidTime => CompareFileResult.FileTimeInvalid,
                        FileContentCategory.Different => CompareFileResult.FileDifferentContent,
                        _ => throw new InvalidOperationException("Contract violation!"), //C++: std::logic_error - unreachable for defined enum values
                    };
                }
            }
        }

        public CompareSymlinkResult GetLinkCategory() => (CompareSymlinkResult)GetCategory();

        public long GetLastWriteTime(SelectSide side) //write time of the link, NOT target!
        {
            //C++: assert(!isEmpty<side>());
            return side == SelectSide.Left ? attrL.ModTime : attrR.ModTime;
        }

        public void SetSyncedTo(SelectSide sideTrg,
                                long lastWriteTimeTrg,
                                long lastWriteTimeSrc) //call after successful sync
        {
            if (sideTrg == SelectSide.Left)
            {
                attrL = new LinkAttributes(lastWriteTimeTrg);
                attrR = new LinkAttributes(lastWriteTimeSrc);
            }
            else
            {
                attrR = new LinkAttributes(lastWriteTimeTrg);
                attrL = new LinkAttributes(lastWriteTimeSrc);
            }

            SetItemName(sideTrg, GetItemName(sideTrg.GetOtherSide()));

            contentCategory = FileContentCategory.Equal;
            categoryDescr = string.Empty;
            SetSyncDir(SyncDirection.None);
        }

        public override void Flip()
        {
            base.Flip(); //C++: FileSystemObject::flip() (the empty child-list walk of the pull-up is a harmless no-op)
            (attrL, attrR) = (attrR, attrL);

            contentCategory = contentCategory switch
            {
                FileContentCategory.LeftNewer => FileContentCategory.RightNewer,
                FileContentCategory.RightNewer => FileContentCategory.LeftNewer,
                _ => contentCategory, //unknown/equal/invalidTime/different/conflict: unchanged
            };
        }

        public override void SetCategoryConflict(string description)
        {
            //C++: assert(!description.empty());
            categoryDescr = description;
            contentCategory = FileContentCategory.Conflict;
        }

        public void SetCategoryInvalidTime(string description)
        {
            //C++: assert(!description.empty());
            categoryDescr = description;
            contentCategory = FileContentCategory.InvalidTime;
        }

        public override string GetCategoryCustomDescription() => categoryDescr; //optional

        public void SetContentCategory(FileContentCategory category)
        {
            //C++: assert(!isEmpty<SelectSide::left>() && !isEmpty<SelectSide::right>());
            //C++: assert(category != FileContentCategory::unknown);
            contentCategory = category;
        }

        public FileContentCategory GetContentCategory()
        {
            //C++: assert(!isEmpty<SelectSide::left>() && !isEmpty<SelectSide::right>());
            return contentCategory;
        }

        public void RemoveItem(SelectSide side)
        {
            if (side == SelectSide.Left)
                attrL = default;
            else
                attrR = default;
            contentCategory = FileContentCategory.Unknown;
            RemoveFsObject(side);
        }

        private LinkAttributes attrL;
        private LinkAttributes attrR;

        private FileContentCategory contentCategory = FileContentCategory.Unknown;
        private string categoryDescr = string.Empty; //optional: custom category description (e.g. FileContentCategory.Conflict or InvalidTime)
    }

    //------------------------------------------------------------------

    public static class FileHierarchy
    {
        //generic descriptions (usecase CSV legend, sync config)
        //TODO (Phase 5): i18n - C++ wraps every string in _()
        public static string GetCategoryDescription(CompareFileResult cmpRes) => cmpRes switch
        {
            CompareFileResult.FileEqual => "Both sides are equal",
            CompareFileResult.FileRenamed => "Items differ in name only",
            CompareFileResult.FileLeftOnly => "Item exists on left side only",
            CompareFileResult.FileRightOnly => "Item exists on right side only",
            CompareFileResult.FileLeftNewer => "Left side is newer",
            CompareFileResult.FileRightNewer => "Right side is newer",
            CompareFileResult.FileDifferentContent => "Items have different content",
            CompareFileResult.FileTimeInvalid or CompareFileResult.FileConflict => "Conflict/item cannot be categorized",
            _ => "" //C++: assert(false); return std::wstring();
        };

        public static string GetSyncOpDescription(SyncOperation op) => op switch
        {
            SyncOperation.SoCreateLeft => "Copy new item to left",
            SyncOperation.SoCreateRight => "Copy new item to right",
            SyncOperation.SoDeleteLeft => "Delete left item",
            SyncOperation.SoDeleteRight => "Delete right item",
            SyncOperation.SoMoveLeftFrom or SyncOperation.SoMoveLeftTo => "Move left file", //move only supported for files
            SyncOperation.SoMoveRightFrom or SyncOperation.SoMoveRightTo => "Move right file",
            SyncOperation.SoOverwriteLeft => "Update left item",
            SyncOperation.SoOverwriteRight => "Update right item",
            SyncOperation.SoDoNothing => "Do nothing",
            SyncOperation.SoEqual => "Both sides are equal",
            SyncOperation.SoRenameLeft => "Rename left item",
            SyncOperation.SoRenameRight => "Rename right item",
            SyncOperation.SoUnresolvedConflict => "Conflict/item cannot be categorized", //not used on GUI, but in .csv
            _ => "" //C++: assert(false); return std::wstring();
        };

        //item-specific descriptions
        public static string GetCategoryDescription(FileSystemObject fsObj)
        {
            string footer = fsObj.HasEquivalentItemNames()
                ? '\n' + FmtPath.Format(fsObj.GetItemName(SelectSide.Left))
                : '\n' + FmtPath.Format(fsObj.GetItemName(SelectSide.Left)) + ' ' + ArrowLeft + '\n' +
                  FmtPath.Format(fsObj.GetItemName(SelectSide.Right)) + ' ' + ArrowRight;

            string descr = fsObj.GetCategoryCustomDescription();
            if (descr.Length != 0)
                return descr + footer;

            CompareFileResult cmpRes = fsObj.GetCategory();
            switch (cmpRes)
            {
                case CompareFileResult.FileEqual:
                case CompareFileResult.FileRenamed:
                case CompareFileResult.FileLeftOnly:
                case CompareFileResult.FileRightOnly:
                case CompareFileResult.FileDifferentContent:
                    return GetCategoryDescription(cmpRes) + footer; //use generic description

                case CompareFileResult.FileLeftNewer:
                case CompareFileResult.FileRightNewer:
                    {
                        descr = GetCategoryDescription(cmpRes);

                        VisitFsObject(fsObj,
                            folder => { }, //
                            file => descr += '\n' + FormatUtcToLocalTime(file.GetLastWriteTime(SelectSide.Left)) + ' ' + ArrowLeft + '\n' +
                                         FormatUtcToLocalTime(file.GetLastWriteTime(SelectSide.Right)) + ' ' + ArrowRight,
                            symlink => descr += '\n' + FormatUtcToLocalTime(symlink.GetLastWriteTime(SelectSide.Left)) + ' ' + ArrowLeft + '\n' +
                                        FormatUtcToLocalTime(symlink.GetLastWriteTime(SelectSide.Right)) + ' ' + ArrowRight);
                        return descr + footer;
                    }

                case CompareFileResult.FileTimeInvalid: //C++: assert(false); //should have getCategoryDescription()!
                case CompareFileResult.FileConflict:
                    return "Error" + footer; //TODO (Phase 5): i18n _("Error")
            }
            return string.Empty; //C++: assert(false); return std::wstring(); - unreachable for defined enum values
        }

        public static string GetSyncOpDescription(FileSystemObject fsObj)
        {
            SyncOperation op = fsObj.GetSyncOperation();

            //C++: languageLayoutIsRtl() ? RTL_MARK + LEFT_ARROW_ANTICLOCK : LTR_MARK + RIGHT_ARROW_CURV_DOWN
            //zen::languageLayoutIsRtl() is false without a translator; no i18n infrastructure yet (TODO Phase 5).
            //Windows bug: RIGHT_ARROW_CURV_DOWN rendering and extent calculation is buggy (see wx+\tooltip.cpp) => need LTR mark!
            string rightArrowDown = LanguageLayoutIsRtl() ? RtlMark + LeftArrowAnticlock : LtrMark + RightArrowCurvDown;

            string GenerateFooter()
            {
                if (fsObj.HasEquivalentItemNames())
                    return '\n' + FmtPath.Format(fsObj.GetItemName(SelectSide.Left));

                string itemNameNew = fsObj.GetItemName(SelectSide.Left);
                string itemNameOld = fsObj.GetItemName(SelectSide.Right);

                SyncDirection dir = GetEffectiveSyncDir(op);
                if (dir != SyncDirection.None)
                {
                    if (dir == SyncDirection.Left)
                        (itemNameNew, itemNameOld) = (itemNameOld, itemNameNew); //std::swap

                    return '\n' + FmtPath.Format(itemNameOld) + ' ' + rightArrowDown + '\n' + FmtPath.Format(itemNameNew);
                }
                else
                    return '\n' +
                           FmtPath.Format(itemNameNew) + ' ' + ArrowLeft + '\n' +
                           FmtPath.Format(itemNameOld) + ' ' + ArrowRight;
            }

            switch (op)
            {
                case SyncOperation.SoCreateLeft:
                case SyncOperation.SoCreateRight:
                case SyncOperation.SoDeleteLeft:
                case SyncOperation.SoDeleteRight:
                case SyncOperation.SoOverwriteLeft:
                case SyncOperation.SoOverwriteRight:
                case SyncOperation.SoDoNothing:
                case SyncOperation.SoEqual:
                case SyncOperation.SoRenameLeft:
                case SyncOperation.SoRenameRight:
                    return GetSyncOpDescription(op) + GenerateFooter();

                case SyncOperation.SoMoveLeftFrom:
                case SyncOperation.SoMoveLeftTo:
                case SyncOperation.SoMoveRightFrom:
                case SyncOperation.SoMoveRightTo:
                    if (fsObj is FilePair fileFrom) //C++: dynamic_cast<const FilePair*>(&fsObj)
                    {
                        FilePair? fileToNullable = fileFrom.GetMovePair();
                        if (fileToNullable is not null)
                        {
                            FilePair fileTo = fileToNullable;

                            bool onLeft = op == SyncOperation.SoMoveLeftFrom || op == SyncOperation.SoMoveLeftTo;
                            bool isMoveSource = op == SyncOperation.SoMoveLeftFrom || op == SyncOperation.SoMoveRightFrom;

                            if (!isMoveSource)
                                (fileFrom, fileTo) = (fileTo, fileFrom); //std::swap(fileFrom, fileTo)

                            string GetRelPath(FileSystemObject fso) => onLeft ? fso.GetRelativePath(SelectSide.Left) : fso.GetRelativePath(SelectSide.Right);

                            string relPathFrom = GetRelPath(fileFrom);
                            string relPathTo = GetRelPath(fileTo);

                            //attention: ::SetWindowText() doesn't handle tab characters correctly in combination with certain file names, so don't use
                            return GetSyncOpDescription(op) + '\n' +
                                   (BeforeLast(relPathFrom, FilePath.FileNameSeparator) ==
                                    BeforeLast(relPathTo, FilePath.FileNameSeparator) ?
                                    //detected pure "rename"
                                    FmtPath.Format(GetItemNameFromPath(relPathFrom)) + ' ' + rightArrowDown + '\n' + //show file name only
                                    FmtPath.Format(GetItemNameFromPath(relPathTo)) :
                                    //"move" or "move + rename"
                                    FmtPath.Format(relPathFrom) + ' ' + rightArrowDown + '\n' +
                                    FmtPath.Format(relPathTo));
                        }
                    }
                    break;

                case SyncOperation.SoUnresolvedConflict:
                    return fsObj.GetSyncOpConflict() + GenerateFooter();
            }
            return string.Empty; //C++: assert(false); return std::wstring();
        }

        public static SyncDirection GetEffectiveSyncDir(SyncOperation syncOp) => syncOp switch
        {
            SyncOperation.SoCreateLeft or SyncOperation.SoDeleteLeft or SyncOperation.SoOverwriteLeft
                or SyncOperation.SoRenameLeft or SyncOperation.SoMoveLeftFrom or SyncOperation.SoMoveLeftTo => SyncDirection.Left,

            SyncOperation.SoCreateRight or SyncOperation.SoDeleteRight or SyncOperation.SoOverwriteRight
                or SyncOperation.SoRenameRight or SyncOperation.SoMoveRightFrom or SyncOperation.SoMoveRightTo => SyncDirection.Right,

            SyncOperation.SoDoNothing or SyncOperation.SoEqual or SyncOperation.SoUnresolvedConflict => SyncDirection.None, //nothing to do
            _ => SyncDirection.None, //C++: switch falls through for undefined values -> SyncDirection::none
        };

        public static string GetShortDisplayNameForFolderPair(AbstractPath itemPathL, AbstractPath itemPathR)
        {
            string commonTrail = string.Empty;
            AbstractPath tmpPathL = itemPathL;
            AbstractPath tmpPathR = itemPathR;
            for (; ; )
            {
                AbstractPath? parentPathL = AbstractFileSystem.GetParentPath(tmpPathL);
                AbstractPath? parentPathR = AbstractFileSystem.GetParentPath(tmpPathR);
                if (parentPathL is null || parentPathR is null)
                    break;

                string itemNameL = AbstractFileSystem.GetItemName(tmpPathL);
                string itemNameR = AbstractFileSystem.GetItemName(tmpPathR);
                if (!EqualNoCase(itemNameL, itemNameR)) //let's compare case-insensitively (even on Linux!)
                    break;

                tmpPathL = parentPathL.Value;
                tmpPathR = parentPathR.Value;

                commonTrail = FilePath.AppendPath(itemNameL, commonTrail);
            }
            if (commonTrail.Length != 0)
                return commonTrail;

            string GetLastComponent(AbstractPath itemPath)
            {
                if (AbstractFileSystem.GetParentPath(itemPath) is null) //= device root
                    return AbstractFileSystem.GetDisplayPath(itemPath);
                return AbstractFileSystem.GetItemName(itemPath);
            }

            if (AbstractFileSystem.IsNullPath(itemPathL))
                return GetLastComponent(itemPathR);
            else if (AbstractFileSystem.IsNullPath(itemPathR))
                return GetLastComponent(itemPathL);
            else
                return GetLastComponent(itemPathL) + " | " +
                       GetLastComponent(itemPathR);
        }

        public static void VisitFsObject(FileSystemObject fsObj,
                                         Action<FolderPair> onFolder,
                                         Action<FilePair> onFile,
                                         Action<SymlinkPair> onSymlink)
        {
            //C++: visitFSObject() + FSObjectVisitor/Accept - type switch replaces the visitor machinery
            switch (fsObj)
            {
                case FolderPair folder:
                    onFolder(folder);
                    break;
                case FilePair file:
                    onFile(file);
                    break;
                case SymlinkPair symlink:
                    onSymlink(symlink);
                    break;
                default:
                    throw new InvalidOperationException("Unreachable: FileSystemObject has exactly three concrete subtypes!");
            }
        }

        public static void VisitFsObjectRecursively(ContainerObject conObj, //consider contained items only
                                                     Action<FolderPair> onFolder,
                                                     Action<FilePair> onFile,
                                                     Action<SymlinkPair> onSymlink)
        {
            foreach (FilePair file in conObj.Files)
                onFile(file);
            foreach (SymlinkPair symlink in conObj.Symlinks)
                onSymlink(symlink);
            foreach (FolderPair subFolder in conObj.Subfolders)
            {
                onFolder(subFolder);
                VisitFsObjectRecursively(subFolder, onFolder, onFile, onSymlink);
            }
        }

        public static void VisitFsObjectRecursively(FileSystemObject fsObj, //consider item and contained items (if folder)
                                                     Action<FolderPair> onFolder,
                                                     Action<FilePair> onFile,
                                                     Action<SymlinkPair> onSymlink)
        {
            VisitFsObject(fsObj,
                folder =>
                {
                    onFolder(folder);
                    VisitFsObjectRecursively(folder, onFolder, onFile, onSymlink);
                },
                onFile, onSymlink);
        }

        //C++: ZstringNoCase comparison = getUpperCase() (NFC normalization + upper-case per code point); the C#
        //approximation mirrors the PathFilter port: ToUpperInvariant() equality - no normalization (see PathFilter.cs caveat).
        internal static bool EqualNoCase(string lhs, string rhs) =>
            string.Equals(lhs.ToUpperInvariant(), rhs.ToUpperInvariant(), StringComparison.Ordinal);

        //C++: anonymous-namespace constants (file_hierarchy.cpp:413-414); unicode arrows -> too small
        private const string ArrowLeft = "<-";
        private const string ArrowRight = "->";

        //C++: zen/zstring.h:88-98 (const wchar_t marks; C#: string constants - char + char would be int addition)
        private const string LtrMark = "\u200E";
        private const string RtlMark = "\u200F";
        private const string RightArrowCurvDown = "\u2935"; //Right Arrow Curving Down: ⤵
        private const string LeftArrowAnticlock = "\u2B8F"; //Anticlockwise Triangle-Headed Top U-Shaped Arrow: ⮏

        //C++: zen::languageLayoutIsRtl() (zen/i18n.h) - false without a translator; no i18n infrastructure yet (TODO Phase 5)
        private static bool LanguageLayoutIsRtl() => false;

        //C++: zen::formatUtcToLocalTime() (zen/format_unit.cpp): local time in "%x  %X" format (locale short date +
        //long time); on error, falls back to a UTC-based "%d-%02d-%02d  %02d:%02d:%02d GMT" format, and finally to
        //"time_t = N". Minimal .NET port: culture "d"/"T" patterns approximate %x/%X; the full locale/time resolver
        //chain arrives with the i18n phase (TODO Phase 5).
        internal static string FormatUtcToLocalTime(long utcTime)
        {
            try
            {
                DateTime localTime = DateTimeOffset.FromUnixTimeSeconds(utcTime).LocalDateTime;
                CultureInfo culture = CultureInfo.CurrentCulture;
                return localTime.ToString("d", culture) + "  " + localTime.ToString("T", culture);
            }
            catch (ArgumentOutOfRangeException) //C++: getLocalTime()/formatTime() error => don't take "no" for an answer!
            {
            }

            //fmtFallback: UTC components + "GMT"
            try
            {
                DateTimeOffset utc = DateTimeOffset.FromUnixTimeSeconds(utcTime);
                return string.Format(CultureInfo.InvariantCulture, "{0}-{1:00}-{2:00}  {3:00}:{4:00}:{5:00} GMT",
                    utc.Year, utc.Month, utc.Day, utc.Hour, utc.Minute, utc.Second);
            }
            catch (ArgumentOutOfRangeException)
            {
                return "time_t = " + utcTime.ToString(CultureInfo.InvariantCulture);
            }
        }

        //C++: zen::getItemName(const Zstring&) = afterLast(itemPath, FILE_NAME_SEPARATOR, IfNotFoundReturn::all) (zen/file_path.h:30)
        private static string GetItemNameFromPath(string itemPath)
        {
            int idx = itemPath.LastIndexOf(FilePath.FileNameSeparator);
            return idx < 0 ? itemPath : itemPath[(idx + 1)..];
        }

        //C++: beforeLast(str, term, IfNotFoundReturn::none) (zen/string_tools.h:349) - "" if the separator is absent
        private static string BeforeLast(string str, char term)
        {
            int idx = str.LastIndexOf(term);
            return idx < 0 ? string.Empty : str[..idx];
        }
    }
}