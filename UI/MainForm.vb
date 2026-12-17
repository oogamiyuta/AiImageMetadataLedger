Imports System.Collections.Generic
Imports System.Drawing
Imports System.IO
Imports System.Windows.Forms

''' <summary>無料版メイン画面: フォルダ/ファイル読み取り、一覧、キーワード検索、詳細表示。</summary>
Public Class MainForm
    Inherits Form

    Private ReadOnly _list As New ListView()
    Private ReadOnly _detail As New TextBox()
    Private ReadOnly _keyword As New TextBox()
    Private ReadOnly _recursive As New CheckBox()
    Private ReadOnly _status As New Label()
    Private _allEntries As New List(Of ImageMetadataEntry)()
    Private _shownEntries As New List(Of ImageMetadataEntry)()

    Public Sub New(Optional demoFolder As String = Nothing)
        Text = Edition.AppName & " (" & Edition.EditionName & ") v" & Edition.Version
        Width = 1100
        Height = 700
        MinimumSize = New Size(800, 500)
        StartPosition = FormStartPosition.CenterScreen
        Font = New Font("Yu Gothic UI", 9.0F)

        Dim top As New FlowLayoutPanel With {
            .Dock = DockStyle.Top, .Height = 76, .Padding = New Padding(8),
            .WrapContents = True}
        Dim btnFolder As New Button With {.Text = "フォルダを開く", .Width = 130, .Height = 30}
        AddHandler btnFolder.Click, AddressOf OnOpenFolder
        Dim btnFile As New Button With {.Text = "ファイルを開く", .Width = 130, .Height = 30}
        AddHandler btnFile.Click, AddressOf OnOpenFiles
        _recursive.Text = "サブフォルダも含む"
        _recursive.Checked = True
        _recursive.Width = 150
        _recursive.Height = 30
        _recursive.TextAlign = ContentAlignment.MiddleLeft
        Dim lblKeyword As New Label With {.Text = "キーワード:", .Width = 80, .Height = 30,
                                          .TextAlign = ContentAlignment.MiddleRight}
        _keyword.Width = 260
        _keyword.Height = 30
        AddHandler _keyword.KeyDown, Sub(sender, e)
                                         If e.KeyCode = Keys.Enter Then ApplySearch()
                                     End Sub
        Dim btnSearch As New Button With {.Text = "検索", .Width = 80, .Height = 30}
        AddHandler btnSearch.Click, Sub(sender, e) ApplySearch()
        Dim btnClear As New Button With {.Text = "全件表示", .Width = 90, .Height = 30}
        AddHandler btnClear.Click, Sub(sender, e)
                                       _keyword.Text = ""
                                       ApplySearch()
                                   End Sub
        top.Controls.AddRange(New Control() {btnFolder, btnFile, _recursive,
                                             lblKeyword, _keyword, btnSearch, btnClear})

        _list.Dock = DockStyle.Fill
        _list.View = View.Details
        _list.FullRowSelect = True
        _list.GridLines = True
        _list.Columns.Add("ファイル名", 240)
        _list.Columns.Add("種別", 140)
        _list.Columns.Add("モデル", 220)
        _list.Columns.Add("シード", 130)
        _list.Columns.Add("サイズ", 100)
        _list.Columns.Add("プロンプト(先頭)", 320)
        AddHandler _list.SelectedIndexChanged, AddressOf OnSelectionChanged

        _detail.Dock = DockStyle.Bottom
        _detail.Height = 220
        _detail.Multiline = True
        _detail.ReadOnly = True
        _detail.ScrollBars = ScrollBars.Both
        _detail.WordWrap = False
        _detail.Font = New Font("Consolas", 9.0F)

        _status.Dock = DockStyle.Bottom
        _status.Height = 24
        _status.Text = "フォルダまたはファイルを開いてください(PNG / JPEG / WebP、元画像は変更しません)"

        Controls.Add(_list)
        Controls.Add(_detail)
        Controls.Add(_status)
        Controls.Add(top)

        If Not String.IsNullOrEmpty(demoFolder) AndAlso Directory.Exists(demoFolder) Then
            LoadFolder(demoFolder)
        End If
    End Sub

    Private Sub OnOpenFolder(sender As Object, e As EventArgs)
        Using dlg As New FolderBrowserDialog With {.Description = "AI生成画像のあるフォルダを選んでください"}
            If dlg.ShowDialog(Me) = DialogResult.OK Then LoadFolder(dlg.SelectedPath)
        End Using
    End Sub

    Private Sub OnOpenFiles(sender As Object, e As EventArgs)
        Using dlg As New OpenFileDialog With {
            .Multiselect = True,
            .Filter = "画像ファイル (*.png;*.jpg;*.jpeg;*.webp)|*.png;*.jpg;*.jpeg;*.webp|すべてのファイル (*.*)|*.*"}
            If dlg.ShowDialog(Me) = DialogResult.OK Then
                _allEntries = New List(Of ImageMetadataEntry)()
                For Each f In dlg.FileNames
                    _allEntries.Add(MetadataScanner.ScanFile(f))
                Next
                ApplySearch()
            End If
        End Using
    End Sub

    Private Sub LoadFolder(folder As String)
        Cursor = Cursors.WaitCursor
        Try
            _allEntries = MetadataScanner.ScanFolder(folder, _recursive.Checked)
            ApplySearch()
        Finally
            Cursor = Cursors.Default
        End Try
    End Sub

    Private Sub ApplySearch()
        _shownEntries = MetadataScanner.KeywordSearch(_allEntries, _keyword.Text)
        _list.BeginUpdate()
        _list.Items.Clear()
        For Each entry In _shownEntries
            Dim promptHead = entry.Prompt.Replace(vbCrLf, " ").Replace(vbLf, " ")
            If promptHead.Length > 80 Then promptHead = promptHead.Substring(0, 80) & "…"
            Dim item As New ListViewItem(New String() {
                entry.FileName, entry.SourceKind, entry.Model, entry.Seed,
                entry.DimensionText, promptHead})
            item.Tag = entry
            _list.Items.Add(item)
        Next
        _list.EndUpdate()
        _status.Text = _shownEntries.Count.ToString() & " 件を表示中(全 " &
                       _allEntries.Count.ToString() & " 件) / 元画像は変更していません"
        _detail.Text = ""
        If _list.Items.Count > 0 Then _list.Items(0).Selected = True
    End Sub

    Private Sub OnSelectionChanged(sender As Object, e As EventArgs)
        If _list.SelectedItems.Count = 0 Then Return
        Dim entry = TryCast(_list.SelectedItems(0).Tag, ImageMetadataEntry)
        If entry IsNot Nothing Then _detail.Text = entry.DetailText()
    End Sub
End Class
