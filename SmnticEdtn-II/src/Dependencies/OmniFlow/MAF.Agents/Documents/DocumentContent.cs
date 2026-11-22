using System;
using System.Collections.Generic;
using System.Text;


    namespace OmniFlow.MAF.Agents.Documents;

    public sealed record DocumentContent(
        string FileName,
        string Source,
        string Text);
