// Copyright (c) CodeScene. All rights reserved.

using System.ComponentModel;
using Codescene.VSExtension.Core.Consts;

namespace Codescene.VSExtension.VS2022.Options
{
    public class SendToChatConverter : StringConverter
    {
        public override bool GetStandardValuesSupported(ITypeDescriptorContext context)
        {
            return true;
        }

        public override bool GetStandardValuesExclusive(ITypeDescriptorContext context)
        {
            return true;
        }

        public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext context)
        {
            return new StandardValuesCollection(new[] { AiPromptConstants.SendToChat.AUTO, AiPromptConstants.SendToChat.CLIPBOARD });
        }
    }
}
